import { createSign } from 'node:crypto';

const BASE_URL = 'https://api.appstoreconnect.apple.com/v1';
const RETRY_STATUS_CODES = new Set([429, 500, 502, 503, 504]);

function requireEnv(name) {
  const value = process.env[name]?.trim();
  if (!value) {
    throw new Error(`Missing required environment variable: ${name}`);
  }
  return value;
}

function generateJwt(issuerId, apiKeyId, apiPrivateKey, ttlSeconds = 600) {
  const header = { alg: 'ES256', kid: apiKeyId, typ: 'JWT' };
  const now = Math.floor(Date.now() / 1000);
  const payload = {
    iss: issuerId,
    aud: 'appstoreconnect-v1',
    iat: now - 60,
    exp: now + ttlSeconds,
  };

  const encodedHeader = Buffer.from(JSON.stringify(header)).toString('base64url');
  const encodedPayload = Buffer.from(JSON.stringify(payload)).toString('base64url');
  const signingInput = `${encodedHeader}.${encodedPayload}`;

  const signer = createSign('SHA256');
  signer.update(signingInput);
  signer.end();
  const signature = signer.sign({
    key: apiPrivateKey,
    dsaEncoding: 'ieee-p1363',
  });

  return `${signingInput}.${Buffer.from(signature).toString('base64url')}`;
}

function tryParseJson(text) {
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

async function sleep(ms) {
  await new Promise((resolve) => setTimeout(resolve, ms));
}

async function apiRequest(path, token, { method = 'GET', body, allowStatuses = [] } = {}) {
  const normalizedPath = path.startsWith('/') ? path.slice(1) : path;
  const url = new URL(normalizedPath, `${BASE_URL}/`);
  const stringifiedBody = body === undefined ? undefined : JSON.stringify(body);

  let lastError;
  for (let attempt = 0; attempt <= 5; attempt++) {
    try {
      const response = await fetch(url, {
        method,
        headers: {
          Authorization: `Bearer ${token}`,
          'Content-Type': 'application/json',
          'Accept-Language': 'en',
        },
        body: stringifiedBody,
      });

      const text = await response.text();
      if (RETRY_STATUS_CODES.has(response.status) && attempt < 5) {
        await sleep(1000 * 2 ** attempt);
        continue;
      }

      const json = text ? tryParseJson(text) : null;
      if (!response.ok && !allowStatuses.includes(response.status)) {
        throw new Error(`${method} ${path} failed (${response.status}): ${text}`);
      }

      return { status: response.status, data: json, raw: text };
    } catch (err) {
      lastError = err;
      if (attempt === 5) break;
      await sleep(1000 * 2 ** attempt);
    }
  }

  throw lastError;
}

async function lookupAppId(bundleId, token) {
  const params = new URLSearchParams({ 'filter[bundleId]': bundleId });
  const { data } = await apiRequest(`/apps?${params}`, token);
  const matches = (data?.data ?? []).filter((app) => app.attributes?.bundleId === bundleId);
  if (matches.length !== 1) {
    throw new Error(`Expected 1 app for bundleId=${bundleId}, found ${matches.length}`);
  }
  return matches[0].id;
}

async function lookupBuild(appId, buildNumber, token) {
  const params = new URLSearchParams({
    'filter[app]': appId,
    'filter[version]': buildNumber,
    'filter[preReleaseVersion.platform]': 'IOS',
    include: 'buildBetaDetail',
    limit: '5',
  });

  for (let attempt = 1; attempt <= 10; attempt++) {
    const { data } = await apiRequest(`/builds?${params}`, token);
    const build = data?.data?.[0];
    if (build) {
      const detail = (data.included ?? []).find((item) => item.type === 'buildBetaDetails') ?? null;
      return { build, detail };
    }
    console.log(`Build ${buildNumber} not visible yet (attempt ${attempt}/10), waiting 15s...`);
    await sleep(15000);
  }

  throw new Error(`Build ${buildNumber} not found in App Store Connect.`);
}

async function waitForComplianceState(buildId, token) {
  for (let attempt = 1; attempt <= 12; attempt++) {
    const { data } = await apiRequest(`/builds/${buildId}/buildBetaDetail`, token);
    const detail = data?.data ?? null;
    const internalState = detail?.attributes?.internalBuildState;
    const externalState = detail?.attributes?.externalBuildState;
    if (
      internalState !== 'MISSING_EXPORT_COMPLIANCE' &&
      externalState !== 'MISSING_EXPORT_COMPLIANCE' &&
      internalState !== 'PROCESSING' &&
      externalState !== 'PROCESSING'
    ) {
      return detail;
    }
    console.log(
      `Waiting for export compliance state to settle (attempt ${attempt}/12): internal=${internalState}, external=${externalState}`
    );
    await sleep(5000);
  }

  const { data } = await apiRequest(`/builds/${buildId}/buildBetaDetail`, token);
  return data?.data ?? null;
}

async function main() {
  const issuerId = requireEnv('APPSTORE_ISSUER_ID');
  const apiKeyId = requireEnv('APPSTORE_API_KEY_ID');
  const apiPrivateKey = requireEnv('APPSTORE_API_PRIVATE_KEY');
  const bundleId = process.env.APP_BUNDLE_ID?.trim() || 'com.dappermagna.twentyfortyeight';
  const buildNumber = requireEnv('BUILD_NUMBER');
  const releaseNotes = (process.env.TESTFLIGHT_RELEASE_NOTES ?? '').trim() || 'Bug fixes and improvements.';

  const token = generateJwt(issuerId, apiKeyId, apiPrivateKey);

  const appId = await lookupAppId(bundleId, token);
  console.log(`Found App Store Connect app ${appId} for ${bundleId}`);

  const { build, detail: initialDetail } = await lookupBuild(appId, buildNumber, token);
  const buildId = build.id;
  console.log(
    `Found build ${buildNumber} (id=${buildId}, processingState=${build.attributes?.processingState}, usesNonExemptEncryption=${build.attributes?.usesNonExemptEncryption})`
  );

  // 1. Export compliance (if not already declared via Info.plist ITSAppUsesNonExemptEncryption)
  if (build.attributes?.usesNonExemptEncryption !== false) {
    const patchBuildRes = await apiRequest(`/builds/${buildId}`, token, {
      method: 'PATCH',
      body: {
        data: {
          id: buildId,
          type: 'builds',
          attributes: { usesNonExemptEncryption: false },
        },
      },
      allowStatuses: [403],
    });
    if (patchBuildRes.status === 403) {
      console.log(
        `API key lacks permission for PATCH /builds/${buildId} (403). Export compliance must come from Info.plist ITSAppUsesNonExemptEncryption or an App Manager/Admin key.`
      );
    } else {
      console.log(`Set usesNonExemptEncryption=false on build ${buildNumber}.`);
    }
  } else {
    console.log('Export compliance already set (usesNonExemptEncryption=false).');
  }

  const detailAfterCompliance =
    build.attributes?.usesNonExemptEncryption === false
      ? await waitForComplianceState(buildId, token)
      : (await apiRequest(`/builds/${buildId}/buildBetaDetail`, token)).data?.data ?? initialDetail;
  console.log(
    `After compliance check: internalBuildState=${detailAfterCompliance?.attributes?.internalBuildState}, externalBuildState=${detailAfterCompliance?.attributes?.externalBuildState}`
  );

  // 2. TestFlight "What to Test" localization
  const { data: locData } = await apiRequest(`/builds/${buildId}/betaBuildLocalizations`, token);
  const existingLoc = (locData?.data ?? []).find((l) => l.attributes?.locale === 'en-US') ?? locData?.data?.[0];
  if (existingLoc) {
    const locRes = await apiRequest(`/betaBuildLocalizations/${existingLoc.id}`, token, {
      method: 'PATCH',
      body: {
        data: {
          id: existingLoc.id,
          type: 'betaBuildLocalizations',
          attributes: { whatsNew: releaseNotes.slice(0, 4000) },
        },
      },
      allowStatuses: [403],
    });
    console.log(
      locRes.status === 403
        ? `API key lacks permission to update betaBuildLocalization (403).`
        : `Updated betaBuildLocalization (${existingLoc.attributes?.locale}) with What to Test notes.`
    );
  } else {
    const locRes = await apiRequest('/betaBuildLocalizations', token, {
      method: 'POST',
      body: {
        data: {
          type: 'betaBuildLocalizations',
          attributes: {
            locale: 'en-US',
            whatsNew: releaseNotes.slice(0, 4000),
          },
          relationships: {
            build: { data: { id: buildId, type: 'builds' } },
          },
        },
      },
      allowStatuses: [403],
    });
    console.log(
      locRes.status === 403
        ? `API key lacks permission to create betaBuildLocalization (403).`
        : 'Created en-US betaBuildLocalization with What to Test notes.'
    );
  }

  // 3. Enable auto-notify for testers if not already enabled
  const currentDetail = detailAfterCompliance ?? initialDetail;
  if (currentDetail && currentDetail.attributes?.autoNotifyEnabled === false) {
    const patchRes = await apiRequest(`/buildBetaDetails/${currentDetail.id}`, token, {
      method: 'PATCH',
      body: {
        data: {
          id: currentDetail.id,
          type: 'buildBetaDetails',
          attributes: { autoNotifyEnabled: true },
        },
      },
      allowStatuses: [403, 409],
    });
    if (patchRes.status === 403) {
      console.log('API key lacks permission to update autoNotifyEnabled (403).');
    } else if (patchRes.status === 409) {
      console.log('Skipped updating autoNotifyEnabled (build already distributed/locked).');
    } else {
      console.log('Enabled autoNotifyEnabled=true on buildBetaDetail.');
    }
  }

  // 4. Inspect and assign beta groups
  const { data: groupsData } = await apiRequest(`/apps/${appId}/betaGroups?limit=200`, token);
  const groups = groupsData?.data ?? [];
  console.log(`Found ${groups.length} TestFlight beta group(s):`);

  const externalGroups = [];
  for (const group of groups) {
    const name = group.attributes?.name ?? group.id;
    const isInternal = Boolean(group.attributes?.isInternalGroup);
    const allBuilds = Boolean(group.attributes?.hasAccessToAllBuilds);
    console.log(`  - ${name} (id=${group.id}, internal=${isInternal}, hasAccessToAllBuilds=${allBuilds})`);

    if (!isInternal) {
      externalGroups.push(group);
    }

    // Internal groups with hasAccessToAllBuilds receive builds automatically once compliance is cleared.
    if (isInternal && allBuilds) {
      continue;
    }

    const { data: groupBuilds } = await apiRequest(
      `/betaGroups/${group.id}/builds?filter[id]=${encodeURIComponent(buildId)}`,
      token
    );
    if ((groupBuilds?.data ?? []).length > 0) {
      console.log(`    Build ${buildNumber} is already assigned to "${name}".`);
      continue;
    }

    const assignRes = await apiRequest(`/betaGroups/${group.id}/relationships/builds`, token, {
      method: 'POST',
      body: {
        data: [{ type: 'builds', id: buildId }],
      },
      allowStatuses: [403, 409],
    });
    if (assignRes.status === 403) {
      console.log(`    API key lacks permission to assign build to "${name}" (403).`);
    } else if (assignRes.status === 409) {
      console.log(`    Could not assign build to "${name}" yet (409): ${assignRes.raw}`);
    } else {
      console.log(`    Assigned build ${buildNumber} to "${name}".`);
    }
  }

  // 5. Submit for Beta App Review if external groups exist and submission is needed
  const { data: detailAfterGroups } = await apiRequest(`/builds/${buildId}/buildBetaDetail`, token);
  const externalStateBefore = detailAfterGroups?.data?.attributes?.externalBuildState;
  const internalStateBefore = detailAfterGroups?.data?.attributes?.internalBuildState;
  console.log(
    `Build beta detail after group assignment: internalBuildState=${internalStateBefore}, externalBuildState=${externalStateBefore}`
  );

  if (externalGroups.length > 0) {
    const { status: subStatus, data: subData } = await apiRequest(
      `/builds/${buildId}/betaAppReviewSubmission`,
      token,
      { allowStatuses: [404] }
    );
    const existingSubmission = subStatus === 200 ? subData?.data : null;

    if (existingSubmission) {
      console.log(
        `Existing Beta App Review submission found: state=${existingSubmission.attributes?.betaReviewState}`
      );
    } else if (externalStateBefore === 'READY_FOR_BETA_SUBMISSION') {
      const submitRes = await apiRequest('/betaAppReviewSubmissions', token, {
        method: 'POST',
        body: {
          data: {
            type: 'betaAppReviewSubmissions',
            relationships: {
              build: { data: { id: buildId, type: 'builds' } },
            },
          },
        },
        allowStatuses: [403, 409],
      });
      if (submitRes.status === 403) {
        console.log('API key lacks permission to submit Beta App Review (403).');
      } else if (submitRes.status === 409) {
        console.log(`Beta App Review submission returned 409: ${submitRes.raw}`);
      } else {
        console.log(
          `Submitted build ${buildNumber} for Beta App Review: state=${submitRes.data?.data?.attributes?.betaReviewState}`
        );
      }
    } else {
      console.log(`External build state is already ${externalStateBefore}; no Beta App Review submission needed.`);
    }
  } else {
    console.log('No external beta groups found; skipping Beta App Review submission.');
  }

  // 6. Final state report
  const { data: finalBuild } = await apiRequest(`/builds/${buildId}?include=buildBetaDetail`, token);
  const finalDetail = (finalBuild?.included ?? []).find((item) => item.type === 'buildBetaDetails');
  const { status: finalSubStatus, data: finalSub } = await apiRequest(
    `/builds/${buildId}/betaAppReviewSubmission`,
    token,
    { allowStatuses: [404] }
  );

  console.log('=== Final TestFlight Build Status ===');
  console.log(
    JSON.stringify(
      {
        buildNumber,
        buildId,
        processingState: finalBuild?.data?.attributes?.processingState,
        usesNonExemptEncryption: finalBuild?.data?.attributes?.usesNonExemptEncryption,
        internalBuildState: finalDetail?.attributes?.internalBuildState,
        externalBuildState: finalDetail?.attributes?.externalBuildState,
        autoNotifyEnabled: finalDetail?.attributes?.autoNotifyEnabled,
        betaReviewState: finalSubStatus === 200 ? finalSub?.data?.attributes?.betaReviewState ?? null : null,
        betaGroups: groups.map((g) => ({
          name: g.attributes?.name,
          isInternalGroup: Boolean(g.attributes?.isInternalGroup),
          hasAccessToAllBuilds: Boolean(g.attributes?.hasAccessToAllBuilds),
        })),
      },
      null,
      2
    )
  );
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
