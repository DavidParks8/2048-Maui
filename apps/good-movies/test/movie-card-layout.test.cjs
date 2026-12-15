const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const path = require('node:path');
const test = require('node:test');

const xaml = readFileSync(
  path.join(__dirname, '../src/GoodMovies.Maui/Components/MovieCardView.xaml'), 'utf8'
);
const elements = [...xaml.matchAll(/<([A-Za-z]+)(?=[\s/>])([^>]*?)>/g)].map(([, name, source]) => ({
  name,
  attributes: Object.fromEntries([...source.matchAll(/([\w.:]+)="([^"]*)"/g)]
    .map(([, key, value]) => [key, value])),
}));

function find(name, matches) {
  const element = elements.find((element) => element.name === name && matches(element.attributes));
  assert.ok(element, `Missing ${name} matching the layout constraint`);
  return element.attributes;
}

const named = (name, id) => find(name, (attributes) => attributes['x:Name'] === id);

test('release status has its own full-width row between the title and chips', () => {
  const grid = named('Grid', 'CardGrid');
  const status = find('Border', (attributes) =>
    attributes['Grid.Row'] === '1' && attributes['Grid.Column'] === '1');
  const chips = find('FlexLayout', (attributes) => attributes['Grid.Row'] === '2');
  const poster = named('Border', 'PosterBorder');

  assert.equal(grid.RowDefinitions, 'Auto,*,Auto');
  assert.equal(status['Grid.ColumnSpan'], '2');
  assert.equal(status.VerticalOptions, 'Start');
  assert.equal(chips['Grid.ColumnSpan'], '2');
  assert.equal(poster['Grid.RowSpan'], '3');
  assert.ok(Number(grid.RowSpacing) > 0);
});

test('card and shadow can grow while the favorite keeps its own space', () => {
  const root = find('ContentView', () => true);
  const card = named('Border', 'CardBorder');
  const shadow = find('Border', (attributes) => attributes.Margin === '0,6,0,0');
  const favorite = named('Button', 'FavoriteButton');
  const spacer = find('Grid', (attributes) =>
    attributes['Grid.Column'] === '2'
    && (attributes['Grid.Row'] === undefined || attributes['Grid.Row'] === '0'));
  const statusText = find('Label', (attributes) =>
    attributes.Text?.includes('CardStatusConverter'));
  const chips = find('FlexLayout', () => true);

  assert.equal(root.HeightRequest, undefined);
  assert.equal(card.HeightRequest, undefined);
  assert.equal(shadow.HeightRequest, undefined);
  assert.ok(card.MinimumHeightRequest);
  assert.equal(spacer.HeightRequest, favorite.HeightRequest);
  assert.equal(spacer.InputTransparent, 'True');
  assert.notEqual(statusText.LineBreakMode, 'NoWrap');
  assert.notEqual(statusText.MaxLines, '1');
  assert.equal(chips.Wrap, 'Wrap');
});
