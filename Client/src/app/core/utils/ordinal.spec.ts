import { compareOrdinal } from './ordinal';

describe('compareOrdinal', () => {
  it('orders Base-62 FractionalIndex keys strictly by ASCII ordinal', () => {
    const shuffled = ['k', '7', 'V', 'F'];
    const sorted = [...shuffled].sort(compareOrdinal);
    expect(sorted).toEqual(['7', 'F', 'V', 'k']);
  });
});
