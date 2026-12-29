import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { CardPriorities } from '../../../core/models/board.models';
import { PublicCardDialogComponent, PublicCardDialogData } from './public-card-dialog.component';

describe('PublicCardDialogComponent', () => {
  let fixture: ComponentFixture<PublicCardDialogComponent>;
  let component: PublicCardDialogComponent;
  const closeSpy = vi.fn();

  const dialogData: PublicCardDialogData = {
    card: {
      id: 'c1',
      columnId: 'col1',
      swimlaneId: null,
      cardNumber: 1,
      cardKey: 'PUB-1',
      title: 'Ship Collaboration',
      descriptionMarkdown: '**Bold update**',
      position: 'V',
      priority: CardPriorities.High,
      startDate: null,
      dueDate: '2026-06-15T00:00:00Z',
      completedAt: null,
      storyPoints: 5,
      coverColor: null,
      coverAttachmentId: null,
      labelIds: [],
      assigneeUsernames: ['alex', 'sam'],
      checklistItemCount: 0,
      completedChecklistItemCount: 0,
      attachmentCount: 0,
      linkCount: 0,
      isBlocked: true,
      activeBlockerCount: 2,
      createdAt: '2026-06-01T00:00:00Z',
      columnEnteredAt: null,
    },
    coverUrl: null,
  };

  beforeEach(async () => {
    closeSpy.mockClear();

    await TestBed.configureTestingModule({
      imports: [PublicCardDialogComponent],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: dialogData },
        { provide: MatDialogRef, useValue: { close: closeSpy } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(PublicCardDialogComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders public card metadata, blocked chip, assignees, and markdown preview', () => {
    const el = fixture.nativeElement as HTMLElement;
    expect(el.getAttribute('data-testid')).toBe('public-card-modal');
    expect(el.textContent).toContain('PUB-1');
    expect(el.textContent).toContain('Ship Collaboration');
    expect(el.textContent).toContain('High');
    expect(el.textContent).toContain('5 pts');
    expect(el.textContent).toContain('alex, sam');
    expect(el.querySelector('[data-testid="modal-blocked-badge"]')?.textContent).toContain(
      'Blocked (2)',
    );
    expect(el.querySelector('.markdown-preview')?.innerHTML).toContain(
      '<strong>Bold update</strong>',
    );
  });

  it('updates displayed card data when updateData is called', () => {
    component.updateData({
      card: {
        ...dialogData.card,
        title: 'Updated Public Card',
        isBlocked: false,
      },
      coverUrl: null,
    });
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Updated Public Card');
    expect(el.querySelector('[data-testid="modal-blocked-badge"]')).toBeNull();
  });
});
