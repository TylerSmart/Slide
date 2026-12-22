import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { BoardBackgroundTypes, CardDensities } from '../../../core/models/board.models';
import { BoardTemplateDto } from '../../../core/models/template.models';
import { TemplateService } from '../../../core/services/template/template.service';
import { detectBrowserTimeZone } from '../../../core/utils/timezone';
import { BoardTemplatePickerDialogComponent } from './board-template-picker-dialog.component';

describe('BoardTemplatePickerDialogComponent', () => {
  let fixture: ComponentFixture<BoardTemplatePickerDialogComponent>;
  let component: BoardTemplatePickerDialogComponent;
  const mockDialogRef = { close: vi.fn() };
  const sampleTemplates: BoardTemplateDto[] = [
    {
      templateKey: 'personal-sprint',
      id: null,
      isBuiltIn: true,
      name: 'Personal Sprint',
      description: 'Weekly sprint setup',
      icon: 'bolt',
      accentColor: '#2563eb',
      backgroundType: BoardBackgroundTypes.Tint,
      defaultCardDensity: CardDensities.Comfortable,
      columns: [],
      labels: [],
      customFields: [],
      createdAt: null,
    },
    {
      templateKey: 'custom:111',
      id: '111',
      isBuiltIn: false,
      name: 'Team Template',
      description: null,
      icon: 'work',
      accentColor: '#16a34a',
      backgroundType: BoardBackgroundTypes.Default,
      defaultCardDensity: CardDensities.Compact,
      columns: [],
      labels: [],
      customFields: [],
      createdAt: '2026-12-17T00:00:00Z',
    },
  ];
  const mockTemplateService = {
    listBoardTemplates: vi.fn(() => of(sampleTemplates)),
    createBoardFromTemplate: vi.fn(() => of({ id: 'b-new', title: 'My Sprint' })),
    deleteBoardTemplate: vi.fn(() => of(undefined)),
  };

  beforeEach(async () => {
    mockDialogRef.close.mockClear();
    mockTemplateService.listBoardTemplates.mockClear();
    mockTemplateService.createBoardFromTemplate.mockClear();

    await TestBed.configureTestingModule({
      imports: [BoardTemplatePickerDialogComponent],
      providers: [
        { provide: TemplateService, useValue: mockTemplateService },
        { provide: MatDialogRef, useValue: mockDialogRef },
        { provide: MAT_DIALOG_DATA, useValue: null },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(BoardTemplatePickerDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads starter and custom templates and submits creation request', () => {
    expect(mockTemplateService.listBoardTemplates).toHaveBeenCalledTimes(1);
    expect(component['builtInTemplates']()).toHaveLength(1);
    expect(component['customTemplates']()).toHaveLength(1);

    component.form.controls.title.setValue('Q1 Sprint');
    component.form.controls.keyPrefix.setValue('Q1SP');
    component['submit']();

    expect(mockTemplateService.createBoardFromTemplate).toHaveBeenCalledWith({
      templateKey: 'personal-sprint',
      title: 'Q1 Sprint',
      keyPrefix: 'Q1SP',
      folderId: null,
      timeZoneId: detectBrowserTimeZone(),
    });
    expect(mockDialogRef.close).toHaveBeenCalledWith(expect.objectContaining({ id: 'b-new' }));
  });
});
