import { peopleWords, waitWords } from './words';

describe('words', () => {
  it('says a wait the way a person would', () => {
    expect(waitWords({ low: 0, high: 10 })).toBe('Up to 10 minutes');
    expect(waitWords({ low: 50, high: 70 })).toBe('About 50 to 70 minutes');
    expect(waitWords({ low: 90, high: 150 })).toBe('About 1½ to 2½ hours');
  });
  it('counts people', () => {
    expect(peopleWords(0)).toBe('You are next');
    expect(peopleWords(1)).toBe('1 person before you');
    expect(peopleWords(9)).toBe('9 people before you');
  });
});
