import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Board } from './api';
import { LiveBoard } from './live-board';

const board = (version: number, nowServing: number): Board => ({
  joinCode: 'a', version, clinic: '', doctor: '', speciality: '', room: '', open: true, nowServing, waiting: [], delayedUntil: null, delayReason: null,
});

describe('LiveBoard', () => {
  it('ignores news that is older than what it shows', () => {
    TestBed.configureTestingModule({ providers: [LiveBoard, provideHttpClient()] });
    const live = TestBed.inject(LiveBoard);
    live.take(board(5, 12));
    live.take(board(4, 11)); // arrived late
    expect(live.board()?.nowServing).toBe(12);
    live.take(board(6, 13));
    expect(live.board()?.nowServing).toBe(13);
  });
});
