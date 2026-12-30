import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Api, Board } from './api';

const RETRY_MS = 3_000;
const CHECK_MS = 30_000;

/**
 * Keeps one board up to date. News arrives through SignalR. After a lost connection the phone asks for the
 * whole board again, and it also asks every 30 seconds in case a message was lost.
 * Add it to a component's `providers`, so that it stops when the page closes.
 */
@Injectable()
export class LiveBoard {
  private readonly api = inject(Api);
  private connection?: HubConnection;
  private code = '';
  private stopped = false;

  readonly board = signal<Board | null>(null);
  readonly online = signal(true);

  constructor() {
    const check = setInterval(() => void this.ask(), CHECK_MS);
    // A phone that was in a pocket wakes up here.
    const wake = () => document.visibilityState === 'visible' && void this.ask();
    document.addEventListener('visibilitychange', wake);
    inject(DestroyRef).onDestroy(() => {
      this.stopped = true;
      clearInterval(check);
      document.removeEventListener('visibilitychange', wake);
      void this.connection?.stop();
    });
  }

  watch(code: string, first?: Board) {
    if (first) this.take(first);
    if (this.code === code) return;
    this.code = code;
    if (!first) this.board.set(null);
    if (this.connection) { void this.connection.stop(); }
    const connection = new HubConnectionBuilder()
      .withUrl('/live')
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => RETRY_MS }) // never give up
      .configureLogging(LogLevel.None)
      .build();
    this.connection = connection;
    connection.on('board', (board: Board) => this.take(board));
    connection.onreconnecting(() => this.online.set(false));
    connection.onreconnected(() => void this.join(connection, code));
    void this.start(connection, code);
  }

  /** Older news than what is on the screen is ignored. Messages can overtake each other. */
  take(board: Board) {
    const shown = this.board();
    if (shown && shown.joinCode === board.joinCode && shown.version > board.version) return;
    this.board.set(board);
  }

  private async start(connection: HubConnection, code: string) {
    while (!this.stopped && this.code === code && connection.state === HubConnectionState.Disconnected) {
      try {
        await connection.start();
        await this.join(connection, code);
      } catch {
        this.online.set(false);
        await new Promise((done) => setTimeout(done, RETRY_MS));
      }
    }
  }

  private async join(connection: HubConnection, code: string) {
    const board = await connection.invoke<Board | null>('Watch', code);
    if (this.code !== code) return;
    if (board) this.take(board);
    this.online.set(true);
  }

  private async ask() {
    if (!this.code) return;
    try { this.take(await this.api.get<Board>(`boards/${this.code}`)); } catch { /* the next check tries again */ }
  }
}
