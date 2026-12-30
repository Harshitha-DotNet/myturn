import { ChangeDetectionStrategy, Component, computed, input, resource } from '@angular/core';
import { toDataURL } from 'qrcode';

/** Today's QR picture. It holds the address of the join page. */
@Component({
  selector: 'app-qr',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (picture.value(); as src) { <img [src]="src" alt="QR code to join the queue" /> }`,
  styles: `:host { display: block; } img { width: 100%; display: block; border-radius: 0.6rem; }`,
})
export class Qr {
  readonly code = input.required<string>();
  private readonly address = computed(() => `${location.origin}/join/${this.code()}`);
  protected readonly picture = resource({
    params: () => this.address(),
    loader: ({ params }) => toDataURL(params, { width: 480, margin: 2, color: { dark: '#0e3b3c', light: '#ffffff' } }),
  });
}
