import { A11yModule } from '@angular/cdk/a11y';
import { Component, DestroyRef, OnInit, computed, effect, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Observable } from 'rxjs';

export interface LightboxImageItem {
  readonly id?: string;
  readonly fileName: string;
  readonly subtitle?: string;
  readonly initialUrl?: string | null;
  readonly loadFullImage?: () => Observable<Blob>;
  readonly onDownload?: () => void;
}

export interface ImageLightboxDialogData {
  readonly images: readonly LightboxImageItem[];
  readonly initialIndex: number;
}

@Component({
  selector: 'app-image-lightbox-dialog',
  imports: [A11yModule, MatButtonModule, MatIconModule, MatTooltipModule],
  host: {
    '(document:keydown)': 'onDocumentKeydown($event)',
  },
  templateUrl: './image-lightbox-dialog.component.html',
  styleUrl: './image-lightbox-dialog.component.scss',
})
export class ImageLightboxDialogComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  protected readonly dialogRef = inject(MatDialogRef<ImageLightboxDialogComponent>);
  protected readonly data = inject<ImageLightboxDialogData>(MAT_DIALOG_DATA);

  protected readonly currentIndex = signal(
    Math.max(0, Math.min(this.data.initialIndex, Math.max(0, this.data.images.length - 1))),
  );
  protected readonly zoomed = signal(false);
  private readonly loadedUrls = signal<Record<number, string>>({});
  private readonly loadingIndices = new Set<number>();
  private readonly createdObjectUrls: string[] = [];

  protected readonly currentItem = computed<LightboxImageItem | null>(
    () => this.data.images[this.currentIndex()] ?? null,
  );

  protected readonly currentUrl = computed<string | null>(() => {
    const idx = this.currentIndex();
    const loaded = this.loadedUrls()[idx];
    if (loaded) {
      return loaded;
    }
    return this.currentItem()?.initialUrl ?? null;
  });

  protected readonly hasMultiple = computed(() => this.data.images.length > 1);

  constructor() {
    this.destroyRef.onDestroy(() => {
      for (const url of this.createdObjectUrls) {
        URL.revokeObjectURL(url);
      }
    });

    effect(() => {
      const idx = this.currentIndex();
      this.ensureLoaded(idx);
    });
  }

  ngOnInit(): void {
    this.ensureLoaded(this.currentIndex());
  }

  protected prev(): void {
    const len = this.data.images.length;
    if (len <= 1) {
      return;
    }
    this.zoomed.set(false);
    this.currentIndex.update((i) => (i - 1 + len) % len);
  }

  protected next(): void {
    const len = this.data.images.length;
    if (len <= 1) {
      return;
    }
    this.zoomed.set(false);
    this.currentIndex.update((i) => (i + 1) % len);
  }

  protected toggleZoom(): void {
    this.zoomed.update((z) => !z);
  }

  protected downloadCurrent(): void {
    this.currentItem()?.onDownload?.();
  }

  protected onDocumentKeydown(event: KeyboardEvent): void {
    if (event.key === 'ArrowLeft') {
      event.preventDefault();
      this.prev();
    } else if (event.key === 'ArrowRight') {
      event.preventDefault();
      this.next();
    }
  }

  private ensureLoaded(idx: number): void {
    const item = this.data.images[idx];
    if (!item?.loadFullImage || this.loadedUrls()[idx] || this.loadingIndices.has(idx)) {
      return;
    }
    this.loadingIndices.add(idx);
    item.loadFullImage().subscribe({
      next: (blob) => {
        const objUrl = URL.createObjectURL(blob);
        this.createdObjectUrls.push(objUrl);
        this.loadedUrls.update((prev) => ({ ...prev, [idx]: objUrl }));
      },
      error: () => {
        this.loadingIndices.delete(idx);
      },
    });
  }
}
