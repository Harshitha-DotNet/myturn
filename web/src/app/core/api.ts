import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface Place { number: number; low: number; high: number }
export interface Board {
  joinCode: string; version: number; clinic: string; doctor: string; speciality: string; room: string; open: boolean;
  nowServing: number | null; waiting: Place[]; delayedUntil: string | null; delayReason: string | null;
}
export type Status = 'Waiting' | 'Called' | 'Done' | 'Missed' | 'Left';
export interface MyTicket { secret: string; number: number; name: string; status: Status; board: Board }
export interface Person { number: number; name: string; status: Status; urgentReason: string | null; joinedAt: string; calledAt: string | null }
export interface Desk { id: number; board: Board; people: Person[]; seen: number }
export interface DoctorRow { id: number; name: string; speciality: string; room: string; queueId: number | null; joinCode: string | null }
export interface Note { id: number; title: string; text: string }
export interface Match { title: string; text: string; similarity: number }
export interface Answer { health: boolean; note: Match | null }
export interface Explained {
  pieces: { id: number; text: string }[]; numbers: number[]; matches: Match[]; minimum: number; health: boolean; prompt: string;
}
export interface Report {
  days: { date: string; seen: number; missed: number; gaveUp: number; averageWait: number | null; averageVisit: number | null }[];
  hours: { hour: number; joined: number; averageWait: number | null }[];
}

/** One small wrapper, so pages can write `await api.get(...)`. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);
  get<T>(url: string) { return firstValueFrom(this.http.get<T>(`/api/${url}`)); }
  post<T>(url: string, body: unknown = {}) { return firstValueFrom(this.http.post<T>(`/api/${url}`, body)); }
  put<T>(url: string, body: unknown) { return firstValueFrom(this.http.put<T>(`/api/${url}`, body)); }
  delete<T>(url: string) { return firstValueFrom(this.http.delete<T>(`/api/${url}`)); }
}

/** The sentence to show when a request fails. The server's own words are best, because it knows the reason. */
export function reason(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) return 'Something went wrong. Try again.';
  if (error.status === 0) return 'No connection. Check your internet and try again.';
  if (error.status === 429) return 'Too many tries. Wait a minute and try again.';
  return error.error?.title ?? 'Something went wrong. Try again.';
}

export const statusOf = (error: unknown) => (error instanceof HttpErrorResponse ? error.status : 0);
