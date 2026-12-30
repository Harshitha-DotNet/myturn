import { Place } from './api';

/** Turns a range into words a person would say. */
export function waitWords(place: Pick<Place, 'low' | 'high'>): string {
  if (place.low === 0) return `Up to ${place.high} minutes`;
  if (place.low === place.high) return `About ${place.low} minutes`;
  if (place.high < 120) return `About ${place.low} to ${place.high} minutes`;
  return `About ${hours(place.low)} to ${hours(place.high)} hours`;
}

const hours = (minutes: number) => {
  const half = Math.round(minutes / 30) / 2;
  return Number.isInteger(half) ? `${half}` : half < 1 ? '½' : `${Math.floor(half)}½`;
};

export const peopleWords = (ahead: number) =>
  ahead === 0 ? 'You are next' : ahead === 1 ? '1 person before you' : `${ahead} people before you`;

export const clock = (time: string) => new Date(time).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
