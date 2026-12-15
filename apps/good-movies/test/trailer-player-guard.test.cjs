const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const handler = readFileSync(
  path.join(__dirname, '../src/GoodMovies.Maui/Platforms/iOS/TrailerPlayerViewHandler.cs'),
  'utf8'
);
const guard = handler.match(/\$\$"""([\s\S]*?)"""/)[1]
  .replaceAll('{{videoKey}}', 'selectedKey')
  .replaceAll('{{loadVersion}}', '7');

function createPlayer(mode = 'inline', playerState = 1) {
  const messages = [];
  const timers = [];
  const events = new Map();
  const video = {
    webkitPresentationMode: mode,
    addEventListener(name, callback) { events.set(name, callback); },
  };
  const player = {
    getVideoData: () => ({ video_id: 'selectedKey' }),
    getPlayerState: () => playerState,
    querySelector: () => video,
  };
  const window = { webkit: { messageHandlers: { goodMoviesPlayer: {
    postMessage: (message) => messages.push(message),
  } } } };
  const document = {
    createElement: () => ({}),
    head: { appendChild() {} },
    documentElement: {},
    getElementById: () => player,
    querySelector: () => null,
  };
  class MutationObserver { observe() {} }
  vm.runInNewContext(guard, {
    window, document, MutationObserver, setInterval() {},
    setTimeout(callback) { timers.push(callback); },
  });
  return {
    messages, video,
    emit(name) { events.get(name)(); },
    flush() { while (timers.length) timers.shift()(); },
  };
}

for (const mode of ['fullscreen', 'inline', undefined]) {
  test(`native X reports a distinct end even when the presentation mode is ${mode}`, () => {
    const player = createPlayer();
    player.emit('webkitbeginfullscreen');
    player.video.webkitPresentationMode = mode;
    player.emit('webkitendfullscreen');
    player.flush();
    assert.deepEqual(player.messages, [
      '7:presentation:inline', '7:playing', '7:presentation:fullscreen', '7:fullscreen:ended',
    ]);
  });
}

test('native X ends playback even before playing reports when presentation mode is unavailable', () => {
  const player = createPlayer(undefined, 3);
  player.emit('webkitendfullscreen');
  player.flush();
  assert.deepEqual(player.messages, [
    '7:presentation:inline', '7:ready', '7:fullscreen:ended',
  ]);
});

test('iPadOS trailer player requests mobile content mode for native fullscreen', () => {
  assert.match(handler, /PreferredContentMode\s*=\s*WKContentMode\.Mobile/);
});

test('fullscreen to picture-in-picture does not end playback', () => {
  const player = createPlayer();
  player.emit('webkitbeginfullscreen');
  player.video.webkitPresentationMode = 'picture-in-picture';
  player.emit('webkitendfullscreen');
  player.flush();
  player.emit('webkitpresentationmodechanged');
  assert.deepEqual(player.messages, [
    '7:presentation:inline', '7:playing', '7:presentation:fullscreen',
    '7:presentation:picture-in-picture',
  ]);

  player.video.webkitPresentationMode = 'inline';
  player.emit('webkitpresentationmodechanged');
  assert.equal(player.messages.at(-1), '7:presentation:inline');
});
