import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { ImageLightboxDialogComponent } from './image-lightbox-dialog.component';

describe('ImageLightboxDialogComponent', () => {
  it('navigates between images, toggles zoom, and invokes download callback', () => {
    const closeSpy = vi.fn();
    const downloadFirst = vi.fn();
    const createUrlSpy = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:full-2');
    const revokeSpy = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);

    const fixture: ComponentFixture<ImageLightboxDialogComponent> = TestBed.configureTestingModule({
      imports: [ImageLightboxDialogComponent],
      providers: [
        { provide: MatDialogRef, useValue: { close: closeSpy } },
        {
          provide: MAT_DIALOG_DATA,
          useValue: {
            initialIndex: 0,
            images: [
              {
                fileName: 'first.png',
                subtitle: '12 KB',
                initialUrl: 'blob:thumb-1',
                onDownload: downloadFirst,
              },
              {
                fileName: 'second.png',
                subtitle: '24 KB',
                loadFullImage: () => of(new Blob(['img'], { type: 'image/png' })),
              },
            ],
          },
        },
      ],
    }).createComponent(ImageLightboxDialogComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('first.png');
    expect(fixture.nativeElement.textContent).toContain('1 / 2');

    (
      fixture.nativeElement.querySelector('[data-testid="lightbox-zoom-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(
      fixture.nativeElement.querySelector('[data-testid="lightbox-img"].is-zoomed'),
    ).toBeTruthy();

    (
      fixture.nativeElement.querySelector(
        '[data-testid="lightbox-download-btn"]',
      ) as HTMLButtonElement
    ).click();
    expect(downloadFirst).toHaveBeenCalledTimes(1);

    (
      fixture.nativeElement.querySelector('[data-testid="lightbox-next-btn"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('second.png');
    expect(
      (fixture.nativeElement.querySelector('[data-testid="lightbox-img"]') as HTMLImageElement).src,
    ).toContain('blob:full-2');

    fixture.destroy();
    expect(revokeSpy).toHaveBeenCalledWith('blob:full-2');
    createUrlSpy.mockRestore();
    revokeSpy.mockRestore();
  });
});
