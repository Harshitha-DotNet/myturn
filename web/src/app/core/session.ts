import { inject, Injectable, signal } from '@angular/core';
import { Api } from './api';

export interface Me { name: string; role: 'Reception' | 'Doctor'; doctorId: number | null }

@Injectable({ providedIn: 'root' })
export class Session {
  private readonly api = inject(Api);
  readonly me = signal<Me | null>(null);

  /** Asks the server who is logged in. The cookie itself is hidden from scripts, on purpose. */
  async load(): Promise<Me | null> {
    if (!this.me()) this.me.set((await this.api.get<Me | null>('me')) ?? null);
    return this.me();
  }
  async login(email: string, password: string) { this.me.set(await this.api.post<Me>('login', { email, password })); }
  async logout() { await this.api.post('logout'); this.me.set(null); }
}
