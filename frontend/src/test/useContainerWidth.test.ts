// T008 (feature 012): band of the public campaign page, by the width of `@container/page`.
import {
  PAGE_SPLIT_MIN, PAGE_SPLIT_WIDE_MIN, getBuilderBand, getPageBand,
} from '../hooks/useContainerWidth';

describe('getPageBand', () => {
  it('uses the Tailwind @4xl (56rem) and @5xl (64rem) container limits', () => {
    expect(PAGE_SPLIT_MIN).toBe(896);
    expect(PAGE_SPLIT_WIDE_MIN).toBe(1024);
  });

  it.each([
    [0, 'compact'],
    [343, 'compact'],
    [720, 'compact'],
    [895, 'compact'],
    [896, 'split'],
    [976, 'split'],
    [1023, 'split'],
    [1024, 'split-wide'],
    [1104, 'split-wide'],
  ] as const)('%i px → %s', (width, band) => {
    expect(getPageBand(width)).toBe(band);
  });

  it('does not change the builder bands', () => {
    expect(getBuilderBand(895)).toBe('narrow');
    expect(getBuilderBand(896)).toBe('medium');
    expect(getBuilderBand(1280)).toBe('wide');
  });
});
