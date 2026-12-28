import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { PortabilityService } from '../../../core/services/portability/portability.service';
import { BoardJsonImportDialogComponent } from './board-json-import-dialog.component';

describe('BoardJsonImportDialogComponent', () => {
  let fixture: ComponentFixture<BoardJsonImportDialogComponent>;
  let component: BoardJsonImportDialogComponent;
  const mockDialogRef = { close: vi.fn() };
  const mockPortabilityService = {
    importBoardJson: vi.fn(() => of({ id: 'b-imported', title: 'Restored' })),
    importBoardZip: vi.fn(() => of({ id: 'b-zip', title: 'Restored Zip' })),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockPortabilityService.importBoardJson.mockClear();
    mockPortabilityService.importBoardZip.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardJsonImportDialogComponent],
      providers: [
        { provide: PortabilityService, useValue: mockPortabilityService },
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: null },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardJsonImportDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('rejects malformed JSON and imports valid Slide JSON backups', () => {
    component['jsonText'].set('{invalid');
    component['submit']();
    expect(component['errorMessage']()).toContain('Invalid JSON');
    expect(mockPortabilityService.importBoardJson).not.toHaveBeenCalled();

    component['jsonText'].set('{"schemaVersion":"1.0","title":"Backup","columns":[]}');
    component.form.controls.titleOverride.setValue('Restored');
    component['submit']();

    expect(mockPortabilityService.importBoardJson).toHaveBeenCalledWith(
      expect.objectContaining({ titleOverride: 'Restored' }),
    );
    expect(mockDialogRef.close).toHaveBeenCalledWith(expect.objectContaining({ id: 'b-imported' }));
  });

  it('submits selected .slide.zip archives via importBoardZip', () => {
    const file = new File(['zip'], 'archive.slide.zip', { type: 'application/zip' });
    component['selectedZipFile'].set(file);
    component.form.controls.keyPrefixOverride.setValue('ARC');
    component['submit']();

    expect(mockPortabilityService.importBoardZip).toHaveBeenCalledWith(
      file,
      expect.objectContaining({ keyPrefixOverride: 'ARC' }),
    );
    expect(mockDialogRef.close).toHaveBeenCalledWith(expect.objectContaining({ id: 'b-zip' }));
  });
});
