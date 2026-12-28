import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ThemeService } from '../../../core/services/theme/theme.service';
import {
  AnalyticsChartComponent,
  contrastRatio,
  parseCssColorToRgb,
  resolveCssColorExpression,
  toRgbString,
} from './analytics-chart.component';

describe('AnalyticsChartComponent', () => {
  let fixture: ComponentFixture<AnalyticsChartComponent>;
  let component: AnalyticsChartComponent;
  let themeService: ThemeService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AnalyticsChartComponent],
      providers: [ThemeService],
    }).compileComponents();

    themeService = TestBed.inject(ThemeService);
    fixture = TestBed.createComponent(AnalyticsChartComponent);
    component = fixture.componentInstance;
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

  afterEach(() => {
    const rootStyle = document.documentElement.style;
    rootStyle.removeProperty('--app-chart-tooltip-bg');
    rootStyle.removeProperty('--app-chart-tooltip-text');
    rootStyle.removeProperty('--app-chart-tooltip-border');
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

  it('parses CSS hex, rgb/rgba, and srgb colors and resolves var()/light-dark() expressions', () => {
    expect(parseCssColorToRgb('#44474e')).toEqual({ r: 68, g: 71, b: 78 });
    expect(parseCssColorToRgb('#abc')).toEqual({ r: 170, g: 187, b: 204 });
    expect(parseCssColorToRgb('rgb(21, 128, 61)')).toEqual({ r: 21, g: 128, b: 61 });
    expect(parseCssColorToRgb('rgba(29 78 216 / 0.5)')).toEqual({ r: 29, g: 78, b: 216 });
    expect(parseCssColorToRgb('color(srgb 0.266667 0.278431 0.305882)')).toEqual({
      r: 68,
      g: 71,
      b: 78,
    });
    expect(parseCssColorToRgb('color(srgb 50% 25% 0% / 0.9)')).toEqual({
      r: 128,
      g: 64,
      b: 0,
    });

    const vars: Record<string, string> = {
      '--mat-sys-on-surface': 'light-dark(#1a1b1f, #e3e2e6)',
      '--nested': 'var(--missing, light-dark(rgb(17, 24, 39), #f3f4f6))',
    };
    const lookup = (name: string): string => vars[name] ?? '';

    expect(resolveCssColorExpression('var(--mat-sys-on-surface)', false, lookup)).toBe('#1a1b1f');
    expect(resolveCssColorExpression('var(--mat-sys-on-surface)', true, lookup)).toBe('#e3e2e6');
    expect(resolveCssColorExpression('var(--nested)', false, lookup)).toBe('rgb(17, 24, 39)');
    expect(resolveCssColorExpression('var(--nested)', true, lookup)).toBe('#f3f4f6');
  });

  it('builds high-contrast tooltips, distinct CFD series colors, legend visibility, and axis spacing across Light and Dark modes', () => {
    const cfdInput = [
      { label: 'Done', data: [1, 2], colorRole: 'success' as const, fill: true, unit: ' cards' },
      { label: 'Active', data: [2, 2], colorRole: 'warning' as const, fill: true, unit: ' cards' },
      { label: 'Backlog', data: [3, 1], colorRole: 'primary' as const, fill: true, unit: ' cards' },
    ];

    for (const mode of ['light', 'dark'] as const) {
      themeService.setMode(mode);
      const isDark = mode === 'dark';
      const config = component.buildChartConfig(
        'line',
        ['Dec 27', 'Dec 28'],
        cfdInput,
        '',
        undefined,
        true,
        true,
        'auto',
        isDark,
      );

      const tooltip = config.options?.plugins?.tooltip;
      expect(tooltip).toBeDefined();
      const bg = parseCssColorToRgb(String(tooltip?.backgroundColor));
      const title = parseCssColorToRgb(String(tooltip?.titleColor));
      const body = parseCssColorToRgb(String(tooltip?.bodyColor));
      const footer = parseCssColorToRgb(String(tooltip?.footerColor));

      expect(bg).not.toBeNull();
      expect(title).not.toBeNull();
      expect(title).toEqual(body);
      expect(title).toEqual(footer);
      expect(contrastRatio(title!, bg!)).toBeGreaterThanOrEqual(12);

      // Series strokes must all be distinct RGB colors (never collapsed to #44474e)
      const strokeColors = config.data.datasets.map((ds) => String(ds.borderColor));
      expect(new Set(strokeColors).size).toBe(3);
      for (const stroke of strokeColors) {
        expect(stroke).not.toBe(toRgbString({ r: 68, g: 71, b: 78 }));
      }

      // Solid swatch callback + top-to-bottom stacked item sort + origin tick spacing
      expect(tooltip?.itemSort).toBeDefined();
      const swatch = (
        tooltip?.callbacks?.labelColor as (ctx: { datasetIndex: number }) => {
          backgroundColor: string;
          borderColor: string;
        }
      )?.call({} as never, { datasetIndex: 0 });
      expect(swatch.backgroundColor).toBe(strokeColors[0]);
      expect(swatch.borderColor).toBe(strokeColors[0]);

      expect(config.options?.plugins?.legend?.display).toBe(true);
      const xTicks = config.options?.scales?.['x']?.ticks as {
        autoSkipPadding?: number;
        padding?: number;
      };
      expect(xTicks.autoSkipPadding).toBe(18);
      expect(xTicks.padding).toBe(8);
    }

    // Single-series chart hides redundant legend by default ('auto')
    const singleBar = component.buildChartConfig(
      'bar',
      ['Dec 28'],
      [{ label: 'Completed Cards', data: [1], colorRole: 'primary', unit: ' cards' }],
      '',
      undefined,
      false,
      true,
      'auto',
      false,
    );
    expect(singleBar.options?.plugins?.legend?.display).toBe(false);
  });

  it('enforces WCAG contrast guardrail fallback when tooltip CSS tokens collapse to identical colors', () => {
    themeService.setMode('light');
    document.documentElement.style.setProperty('--app-chart-tooltip-bg', '#44474e');
    document.documentElement.style.setProperty('--app-chart-tooltip-text', '#44474e');
    document.documentElement.style.setProperty('--app-chart-tooltip-border', '#44474e');

    const config = component.buildChartConfig(
      'line',
      ['Dec 27', 'Dec 28'],
      [{ label: 'Done', data: [1, 2], colorRole: 'success', fill: true }],
      '',
      undefined,
      true,
      true,
      'auto',
      false,
    );

    const tooltip = config.options?.plugins?.tooltip;
    const bg = parseCssColorToRgb(String(tooltip?.backgroundColor));
    const text = parseCssColorToRgb(String(tooltip?.titleColor));
    expect(bg).not.toBeNull();
    expect(text).not.toBeNull();
    expect(contrastRatio(text!, bg!)).toBeGreaterThanOrEqual(12);
    expect(tooltip?.footerColor).toBe(tooltip?.titleColor);
  });
});
