import { getAvatarColors, getAvatarInitials } from './avatar';

describe('avatar utils', () => {
  it('derives two-letter initials from compound and single-word usernames', () => {
    expect(getAvatarInitials('maya.chen')).toBe('MC');
    expect(getAvatarInitials('john_doe')).toBe('JD');
    expect(getAvatarInitials('Tyler')).toBe('TY');
    expect(getAvatarInitials('a')).toBe('A');
    expect(getAvatarInitials('')).toBe('?');
  });

  it('produces deterministic high-contrast colors per username', () => {
    const a1 = getAvatarColors('alice');
    const a2 = getAvatarColors('ALICE');
    expect(a1).toEqual(a2);
    expect(a1.fg).toBe('#ffffff');
    expect(a1.bg).toMatch(/^#[0-9a-f]{6}$/i);
  });
});
