import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { CalendarFeedService } from '../../../core/services/calendar-feed/calendar-feed.service';
import { CalendarFeedPanelComponent } from './calendar-feed-panel.component';

describe('CalendarFeedPanelComponent', () => {
  let fixture: ComponentFixture<CalendarFeedPanelComponent>;
  let component: CalendarFeedPanelComponent;
  const mockCalendarService = {
    getFeedStatus: vi.fn(() =>
      of({ hasToken: false, isActive: false, token: null, feedPath: null, updatedAt: null }),
    ),
    generateOrRotateToken: vi.fn(() =>
      of({
        hasToken: true,
        isActive: true,
        token: 'abc',
        feedPath: '/api/calendar/abc.ics',
        updatedAt: '2026-12-17T00:00:00Z',
      }),
    ),
    revokeToken: vi.fn(() => of(undefined)),
  };
  const mockSnackBar = { open: vi.fn() };

  beforeEach(async () => {
    mockCalendarService.getFeedStatus.mockClear();
    mockCalendarService.generateOrRotateToken.mockClear();
    mockCalendarService.revokeToken.mockClear();

    await TestBed.configureTestingModule({
      imports: [CalendarFeedPanelComponent],
      providers: [
        { provide: CalendarFeedService, useValue: mockCalendarService },
        { provide: MatSnackBar, useValue: mockSnackBar },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CalendarFeedPanelComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('mints and revokes calendar feed URL cleanly', () => {
    component['generateOrRotate']();
    fixture.detectChanges();
    expect(mockCalendarService.generateOrRotateToken).toHaveBeenCalledTimes(1);
    const input = fixture.nativeElement.querySelector(
      '[data-testid="ics-feed-url-input"]',
    ) as HTMLInputElement;
    expect(input?.value).toContain('/api/calendar/abc.ics');

    component['revoke']();
    fixture.detectChanges();
    expect(mockCalendarService.revokeToken).toHaveBeenCalledTimes(1);
  });
});
