import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ThemeService } from '../../../core/services/theme/theme.service';
import { AnalyticsChartComponent } from './analytics-chart.component';

describe('AnalyticsChartComponent', () => {
  let fixture: ComponentFixture<AnalyticsChartComponent>;
  let themeService: ThemeService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AnalyticsChartComponent],
      providers: [ThemeService],
    }).compileComponents();

    themeService = TestBed.inject(ThemeService);
    fixture = TestBed.createComponent(AnalyticsChartComponent);
    fixture.componentRef.setInput('type', 'line');
    fixture.componentRef.setInput('stacked', true);
    fixture.componentRef.setInput('labels', ['Dec 16', 'Dec 17']);
    fixture.componentRef.setInput('datasets', [
      { label: 'Done', data: [1, 2], colorRole: 'success', fill: true, unit: ' cards' },
      { label: 'Active', data: [2, 2], colorRole: 'warning', fill: true, unit: ' cards' },
    ]);
    fixture.componentRef.setInput('ariaLabel', 'Cumulative flow diagram');
    fixture.detectChanges();
  });

  it('renders the canvas with aria-label and configured height', () => {
    const canvas = fixture.nativeElement.querySelector('canvas') as HTMLCanvasElement;
    expect(canvas).not.toBeNull();
    expect(canvas.getAttribute('aria-label')).toBe('Cumulative flow diagram');
    const wrap = fixture.nativeElement.querySelector('.chart-wrap') as HTMLElement;
    expect(wrap.style.height).toBe('210px');
  });

  it('supports bar chart inputs and keeps theme-independent chart tokens updated on Light/Dark switches', () => {
    fixture.componentRef.setInput('type', 'bar');
    fixture.componentRef.setInput('stacked', false);
    fixture.componentRef.setInput('heightPx', 220);
    fixture.detectChanges();

    const wrap = fixture.nativeElement.querySelector('.chart-wrap') as HTMLElement;
    expect(wrap.style.height).toBe('220px');

    const style = document.documentElement.style;
    const readTokens = (): string[] => [
      style.getPropertyValue('--app-chart-1').trim(),
      style.getPropertyValue('--app-chart-2').trim(),
      style.getPropertyValue('--app-chart-3').trim(),
      style.getPropertyValue('--app-chart-4').trim(),
    ];

    themeService.setMode('light');
    themeService.setThemeColor('azure');
    fixture.detectChanges();

    const lightTokens = readTokens();
    expect(new Set(lightTokens).size).toBe(4);

    for (const colorId of ['red', 'amber', 'green']) {
      themeService.setThemeColor(colorId);
      fixture.detectChanges();
      expect(readTokens()).toEqual(lightTokens);
    }

    themeService.setMode('dark');
    fixture.detectChanges();
    const darkTokens = readTokens();
    expect(new Set(darkTokens).size).toBe(4);
    expect(darkTokens).not.toEqual(lightTokens);
  });
});
