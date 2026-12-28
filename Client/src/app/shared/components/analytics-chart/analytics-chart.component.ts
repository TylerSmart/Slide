import { Component, DestroyRef, ElementRef, effect, inject, input, viewChild } from '@angular/core';
import {
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  ChartConfiguration,
  ChartDataset,
  Filler,
  Legend,
  LegendElement,
  LegendItem,
  LinearScale,
  LineController,
  LineElement,
  Plugin,
  PointElement,
  Tooltip,
} from 'chart.js';
import { ThemeService } from '../../../core/services/theme/theme.service';

Chart.register(
  CategoryScale,
  LinearScale,
  BarController,
  BarElement,
  LineController,
  LineElement,
  PointElement,
  Filler,
  Tooltip,
  Legend,
);

export type AnalyticsChartColorRole =
  'primary' | 'secondary' | 'tertiary' | 'quaternary' | 'error' | 'success' | 'warning' | 'neutral';

export interface AnalyticsChartDataset {
  readonly label: string;
  readonly data: readonly (number | null)[];
  readonly colorRole: AnalyticsChartColorRole;
  readonly dashed?: boolean;
  readonly fill?: boolean;
  readonly fillAlpha?: number;
  readonly unit?: string;
}

export interface RgbColor {
  readonly r: number;
  readonly g: number;
  readonly b: number;
}

interface ColorRoleSpec {
  readonly expr: string;
  readonly light: RgbColor;
  readonly dark: RgbColor;
}

const COLOR_ROLE_SPEC: Record<AnalyticsChartColorRole, ColorRoleSpec> = {
  primary: {
    expr: 'var(--app-chart-1)',
    light: { r: 29, g: 78, b: 216 },
    dark: { r: 96, g: 165, b: 250 },
  },
  secondary: {
    expr: 'var(--app-chart-2)',
    light: { r: 124, g: 58, b: 237 },
    dark: { r: 192, g: 132, b: 252 },
  },
  tertiary: {
    expr: 'var(--app-chart-3)',
    light: { r: 15, g: 118, b: 110 },
    dark: { r: 45, g: 212, b: 191 },
  },
  quaternary: {
    expr: 'var(--app-chart-4)',
    light: { r: 219, g: 39, b: 119 },
    dark: { r: 244, g: 114, b: 182 },
  },
  success: {
    expr: 'var(--app-chart-success, var(--app-success))',
    light: { r: 21, g: 128, b: 61 },
    dark: { r: 74, g: 222, b: 128 },
  },
  warning: {
    expr: 'var(--app-chart-warning, var(--app-warning))',
    light: { r: 217, g: 119, b: 6 },
    dark: { r: 251, g: 191, b: 36 },
  },
  error: {
    expr: 'var(--mat-sys-error)',
    light: { r: 186, g: 26, b: 26 },
    dark: { r: 255, g: 180, b: 171 },
  },
  neutral: {
    expr: 'var(--mat-sys-on-surface-variant)',
    light: { r: 71, g: 85, b: 105 },
    dark: { r: 148, g: 163, b: 184 },
  },
};

const CARD_BG_FALLBACK: Readonly<{ light: RgbColor; dark: RgbColor }> = {
  light: { r: 244, g: 243, b: 246 },
  dark: { r: 29, g: 30, b: 36 },
};

const TEXT_PRIMARY_FALLBACK: Readonly<{ light: RgbColor; dark: RgbColor }> = {
  light: { r: 26, g: 27, b: 31 },
  dark: { r: 227, g: 226, b: 230 },
};

const AXIS_TEXT_FALLBACK: Readonly<{ light: RgbColor; dark: RgbColor }> = {
  light: { r: 68, g: 71, b: 78 },
  dark: { r: 196, g: 198, b: 208 },
};

const OUTLINE_FALLBACK: Readonly<{ light: RgbColor; dark: RgbColor }> = {
  light: { r: 196, g: 198, b: 208 },
  dark: { r: 68, g: 71, b: 78 },
};

const TOOLTIP_BG_FALLBACK: Readonly<{ light: RgbColor; dark: RgbColor }> = {
  light: { r: 255, g: 255, b: 255 },
  dark: { r: 30, g: 32, b: 40 },
};

const TOOLTIP_TEXT_FALLBACK: Readonly<{ light: RgbColor; dark: RgbColor }> = {
  light: { r: 17, g: 24, b: 39 },
  dark: { r: 243, g: 244, b: 246 },
};

const TOOLTIP_BORDER_FALLBACK: Readonly<{ light: RgbColor; dark: RgbColor }> = {
  light: { r: 203, g: 213, b: 225 },
  dark: { r: 75, g: 85, b: 99 },
};

function clampByte(n: number): number {
  return Math.max(0, Math.min(255, Math.round(n)));
}

function splitTopLevelArgs(inner: string): string[] {
  const args: string[] = [];
  let depth = 0;
  let start = 0;
  for (let i = 0; i < inner.length; i++) {
    const ch = inner[i];
    if (ch === '(') {
      depth++;
    } else if (ch === ')') {
      depth = Math.max(0, depth - 1);
    } else if (ch === ',' && depth === 0) {
      args.push(inner.slice(start, i).trim());
      start = i + 1;
    }
  }
  args.push(inner.slice(start).trim());
  return args;
}

export function parseCssColorToRgb(raw: string): RgbColor | null {
  const trimmed = raw.trim();
  if (!trimmed) {
    return null;
  }

  const hexMatch = trimmed.match(/^#([0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$/i);
  if (hexMatch) {
    const h = hexMatch[1];
    if (h.length === 3 || h.length === 4) {
      return {
        r: Number.parseInt(`${h[0]}${h[0]}`, 16),
        g: Number.parseInt(`${h[1]}${h[1]}`, 16),
        b: Number.parseInt(`${h[2]}${h[2]}`, 16),
      };
    }
    return {
      r: Number.parseInt(h.slice(0, 2), 16),
      g: Number.parseInt(h.slice(2, 4), 16),
      b: Number.parseInt(h.slice(4, 6), 16),
    };
  }

  const rgbMatch = trimmed.match(/^rgba?\(\s*([^)]+)\)$/i);
  if (rgbMatch) {
    const body = rgbMatch[1].split('/')[0].trim();
    const parts = body.includes(',') ? body.split(',') : body.split(/\s+/);
    if (parts.length >= 3) {
      const channels = parts.slice(0, 3).map((token) => {
        const t = token.trim();
        if (t.endsWith('%')) {
          const pct = Number.parseFloat(t.slice(0, -1));
          return Number.isFinite(pct) ? clampByte((pct / 100) * 255) : Number.NaN;
        }
        const val = Number.parseFloat(t);
        return Number.isFinite(val) ? clampByte(val) : Number.NaN;
      });
      if (channels.every((c) => !Number.isNaN(c))) {
        return { r: channels[0], g: channels[1], b: channels[2] };
      }
    }
  }

  const srgbMatch = trimmed.match(/^color\(\s*srgb\s+([^)/]+)(?:\/[^)]*)?\)$/i);
  if (srgbMatch) {
    const parts = srgbMatch[1].trim().split(/\s+/);
    if (parts.length >= 3) {
      const channels = parts.slice(0, 3).map((token) => {
        const t = token.trim();
        if (t.endsWith('%')) {
          const pct = Number.parseFloat(t.slice(0, -1));
          return Number.isFinite(pct) ? clampByte((pct / 100) * 255) : Number.NaN;
        }
        const val = Number.parseFloat(t);
        return Number.isFinite(val) ? clampByte(val * 255) : Number.NaN;
      });
      if (channels.every((c) => !Number.isNaN(c))) {
        return { r: channels[0], g: channels[1], b: channels[2] };
      }
    }
  }

  return null;
}

export function resolveCssColorExpression(
  expr: string,
  isDark: boolean,
  lookupVar: (name: string) => string,
  depth = 0,
): string {
  const trimmed = expr.trim();
  if (!trimmed || depth > 6) {
    return trimmed;
  }

  const lower = trimmed.toLowerCase();
  if (lower.startsWith('var(') && trimmed.endsWith(')')) {
    const inner = trimmed.slice(4, -1).trim();
    const parts = splitTopLevelArgs(inner);
    const varName = parts[0]?.trim() ?? '';
    const fallback = parts.length > 1 ? parts.slice(1).join(', ').trim() : '';
    const rawValue = varName ? lookupVar(varName).trim() : '';
    if (rawValue) {
      const resolved = resolveCssColorExpression(rawValue, isDark, lookupVar, depth + 1);
      if (resolved) {
        return resolved;
      }
    }
    return fallback ? resolveCssColorExpression(fallback, isDark, lookupVar, depth + 1) : '';
  }

  if (lower.startsWith('light-dark(') && trimmed.endsWith(')')) {
    const inner = trimmed.slice('light-dark('.length, -1).trim();
    const parts = splitTopLevelArgs(inner);
    if (parts.length >= 2) {
      const chosen = isDark ? parts[1] : parts[0];
      return resolveCssColorExpression(chosen, isDark, lookupVar, depth + 1);
    }
  }

  return trimmed;
}

export function toRgbString(c: RgbColor): string {
  return `rgb(${clampByte(c.r)}, ${clampByte(c.g)}, ${clampByte(c.b)})`;
}

export function toRgbaString(c: RgbColor, alpha: number): string {
  const safeAlpha = Math.max(0, Math.min(1, alpha));
  return `rgba(${clampByte(c.r)}, ${clampByte(c.g)}, ${clampByte(c.b)}, ${safeAlpha})`;
}

function channelLuminance(c8: number): number {
  const srgb = clampByte(c8) / 255;
  return srgb <= 0.03928 ? srgb / 12.92 : ((srgb + 0.055) / 1.055) ** 2.4;
}

function relativeLuminance(c: RgbColor): number {
  return (
    0.2126 * channelLuminance(c.r) + 0.7152 * channelLuminance(c.g) + 0.0722 * channelLuminance(c.b)
  );
}

export function contrastRatio(fg: RgbColor, bg: RgbColor): number {
  const l1 = relativeLuminance(fg);
  const l2 = relativeLuminance(bg);
  const lighter = Math.max(l1, l2);
  const darker = Math.min(l1, l2);
  return (lighter + 0.05) / (darker + 0.05);
}

type LegendWithSpacingHook = LegendElement<'line' | 'bar'> & {
  __slideSpacingWrapped?: boolean;
};

function attachLegendSpacing(chart: Chart<'line' | 'bar', (number | null)[], string>): void {
  const legend = chart.legend as LegendWithSpacingHook | undefined;
  if (!legend || legend.__slideSpacingWrapped) {
    return;
  }
  legend.__slideSpacingWrapped = true;
  const originalFit = legend.fit.bind(legend);
  legend.fit = () => {
    originalFit();
    if (legend.options?.display) {
      legend.height += 10;
    }
  };
}

const LEGEND_SPACING_PLUGIN: Plugin<'line' | 'bar'> = {
  id: 'slideLegendSpacing',
  afterInit: attachLegendSpacing,
  beforeLayout: attachLegendSpacing,
};

@Component({
  selector: 'app-analytics-chart',
  templateUrl: './analytics-chart.component.html',
  styleUrl: './analytics-chart.component.scss',
})
export class AnalyticsChartComponent {
  private readonly themeService = inject(ThemeService, { optional: true });
  private readonly destroyRef = inject(DestroyRef);

  private readonly chartCanvas = viewChild<ElementRef<HTMLCanvasElement>>('chartCanvas');

  readonly type = input<'line' | 'bar'>('line');
  readonly labels = input.required<readonly string[]>();
  readonly datasets = input.required<readonly AnalyticsChartDataset[]>();
  readonly ariaLabel = input.required<string>();
  readonly yAxisUnit = input<string>('');
  readonly suggestedMax = input<number | undefined>(undefined);
  readonly heightPx = input<number>(210);
  readonly stacked = input<boolean>(false);
  readonly integerTicks = input<boolean>(false);
  readonly showLegend = input<boolean | 'auto'>('auto');

  private chartInstance: Chart<'line' | 'bar', (number | null)[], string> | null = null;
  private renderedType: 'line' | 'bar' | null = null;

  constructor() {
    effect(() => {
      const canvas = this.chartCanvas()?.nativeElement;
      const chartType = this.type();
      const xLabels = this.labels();
      const rawDatasets = this.datasets();
      const unit = this.yAxisUnit();
      const maxY = this.suggestedMax();
      const isStacked = this.stacked();
      const useIntegerTicks = this.integerTicks();
      const legendPref = this.showLegend();

      // Track theme & typography changes so Light/Dark/font switches repaint Canvas immediately.
      void this.themeService?.effectiveTheme();
      void this.themeService?.mode();
      void this.themeService?.themeColor();
      void this.themeService?.fontFamily();

      if (!canvas) {
        return;
      }

      if (typeof navigator !== 'undefined' && /jsdom/i.test(navigator.userAgent)) {
        return;
      }

      const ctx = (() => {
        try {
          return canvas.getContext('2d');
        } catch {
          return null;
        }
      })();
      if (!ctx) {
        return;
      }

      const config = this.buildChartConfig(
        chartType,
        xLabels,
        rawDatasets,
        unit,
        maxY,
        isStacked,
        useIntegerTicks,
        legendPref,
      );

      if (this.chartInstance && this.renderedType === chartType) {
        this.chartInstance.data = config.data;
        if (config.options) {
          this.chartInstance.options = config.options;
        }
        this.chartInstance.update('none');
      } else {
        this.chartInstance?.destroy();
        this.chartInstance = new Chart(ctx, config);
        this.renderedType = chartType;
      }
    });

    this.destroyRef.onDestroy(() => {
      this.chartInstance?.destroy();
      this.chartInstance = null;
    });
  }

  buildChartConfig(
    chartType: 'line' | 'bar',
    xLabels: readonly string[],
    rawDatasets: readonly AnalyticsChartDataset[],
    yAxisUnit: string,
    suggestedMax: number | undefined,
    stacked: boolean,
    integerTicks: boolean,
    showLegend: boolean | 'auto' = 'auto',
    isDarkOverride?: boolean,
  ): ChartConfiguration<'line' | 'bar', (number | null)[], string> {
    const isDark = isDarkOverride ?? this.detectDarkMode();
    const lookupVar = this.createVarLookup();

    const resolveRgb = (expr: string, fallback: RgbColor): RgbColor => {
      const resolvedExpr = resolveCssColorExpression(expr, isDark, lookupVar);
      return parseCssColorToRgb(resolvedExpr) ?? fallback;
    };

    const cardBgFallback = isDark ? CARD_BG_FALLBACK.dark : CARD_BG_FALLBACK.light;
    const cardBg = resolveRgb('var(--mat-sys-surface-container-low)', cardBgFallback);

    const textPrimaryFallback = isDark ? TEXT_PRIMARY_FALLBACK.dark : TEXT_PRIMARY_FALLBACK.light;
    const candidateTextPrimary = resolveRgb('var(--mat-sys-on-surface)', textPrimaryFallback);
    const textPrimary =
      contrastRatio(candidateTextPrimary, cardBg) >= 7 ? candidateTextPrimary : textPrimaryFallback;

    const axisTextFallback = isDark ? AXIS_TEXT_FALLBACK.dark : AXIS_TEXT_FALLBACK.light;
    const candidateAxisText = resolveRgb('var(--mat-sys-on-surface-variant)', axisTextFallback);
    const axisText =
      contrastRatio(candidateAxisText, cardBg) >= 4.5 ? candidateAxisText : axisTextFallback;

    const outlineFallback = isDark ? OUTLINE_FALLBACK.dark : OUTLINE_FALLBACK.light;
    const outline = resolveRgb('var(--mat-sys-outline-variant)', outlineFallback);

    const tooltipBgFallback = isDark ? TOOLTIP_BG_FALLBACK.dark : TOOLTIP_BG_FALLBACK.light;
    const tooltipTextFallback = isDark ? TOOLTIP_TEXT_FALLBACK.dark : TOOLTIP_TEXT_FALLBACK.light;
    const tooltipBorderFallback = isDark
      ? TOOLTIP_BORDER_FALLBACK.dark
      : TOOLTIP_BORDER_FALLBACK.light;

    let tooltipBg = resolveRgb('var(--app-chart-tooltip-bg)', tooltipBgFallback);
    let tooltipText = resolveRgb('var(--app-chart-tooltip-text)', tooltipTextFallback);
    let tooltipBorder = resolveRgb('var(--app-chart-tooltip-border)', tooltipBorderFallback);

    if (contrastRatio(tooltipText, tooltipBg) < 7) {
      tooltipBg = tooltipBgFallback;
      tooltipText = tooltipTextFallback;
      tooltipBorder = tooltipBorderFallback;
    }

    const textPrimaryRgb = toRgbString(textPrimary);
    const axisTextRgb = toRgbString(axisText);
    const outlineRgb = toRgbString(outline);
    const gridColor = toRgbaString(outline, isDark ? 0.35 : 0.45);
    const tooltipBgRgb = toRgbString(tooltipBg);
    const tooltipTextRgb = toRgbString(tooltipText);
    const tooltipBorderRgb = toRgbString(tooltipBorder);

    const rawFont = lookupVar('--app-font-family').trim();
    const fontFamily = rawFont || 'Roboto, sans-serif';

    const datasetUnits = rawDatasets.map((d) => d.unit ?? yAxisUnit);
    const isDense = xLabels.length > 72;

    const datasetStrokeColors: string[] = [];
    const chartDatasets: ChartDataset<'line' | 'bar', (number | null)[]>[] = rawDatasets.map(
      (ds, idx) => {
        const spec = COLOR_ROLE_SPEC[ds.colorRole];
        const fallback = isDark ? spec.dark : spec.light;
        const stroke = resolveRgb(spec.expr, fallback);
        const strokeRgb = toRgbString(stroke);
        datasetStrokeColors.push(strokeRgb);

        if (chartType === 'bar') {
          const barDataset: ChartDataset<'bar', (number | null)[]> = {
            type: 'bar',
            label: ds.label,
            data: [...ds.data],
            backgroundColor: toRgbaString(stroke, 0.86),
            borderColor: strokeRgb,
            borderWidth: isDense ? 0 : 1,
            borderRadius: isDense ? 1 : 4,
            maxBarThickness: 32,
            categoryPercentage: isDense ? 0.92 : 0.78,
            barPercentage: isDense ? 0.95 : 0.85,
          };
          return barDataset;
        }

        const lineDataset: ChartDataset<'line', (number | null)[]> = {
          type: 'line',
          label: ds.label,
          data: [...ds.data],
          borderColor: strokeRgb,
          backgroundColor: stacked
            ? toRgbaString(stroke, ds.fillAlpha ?? (isDark ? 0.3 : 0.26))
            : ds.fill
              ? toRgbaString(stroke, ds.fillAlpha ?? 0.18)
              : strokeRgb,
          fill: stacked ? (idx === 0 ? 'origin' : '-1') : (ds.fill ?? false),
          borderWidth: 2.25,
          borderDash: ds.dashed ? [5, 4] : [],
          tension: 0.25,
          spanGaps: true,
          pointRadius: xLabels.length <= 2 ? 4 : isDense ? 0 : 2.5,
          pointBackgroundColor: strokeRgb,
          pointBorderColor: strokeRgb,
          pointHoverRadius: 5,
          pointHoverBackgroundColor: strokeRgb,
          pointHoverBorderColor: tooltipBgRgb,
          pointHoverBorderWidth: 2,
          pointHitRadius: 10,
        };
        return lineDataset;
      },
    );

    const legendVisible = showLegend === 'auto' ? rawDatasets.length > 1 : showLegend;

    const allNonPositive = rawDatasets.every((ds) => ds.data.every((v) => v === null || v <= 0));
    const effectiveSuggestedMax =
      suggestedMax !== undefined ? suggestedMax : allNonPositive ? 4 : undefined;

    return {
      type: chartType,
      data: {
        labels: [...xLabels],
        datasets: chartDatasets,
      },
      plugins: [LEGEND_SPACING_PLUGIN],
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: false,
        layout: {
          padding: { top: 6, right: 12, bottom: 2, left: 4 },
        },
        interaction: {
          mode: 'index',
          intersect: false,
        },
        plugins: {
          legend: {
            display: legendVisible,
            position: 'top',
            align: 'end',
            labels: {
              color: textPrimaryRgb,
              boxWidth: 10,
              boxHeight: 10,
              padding: 14,
              usePointStyle: true,
              pointStyle: 'circle',
              font: { family: fontFamily, size: 12, weight: 500 },
              generateLabels: (chart) => {
                const defaultGen = Chart.defaults.plugins?.legend?.labels?.generateLabels;
                const items: LegendItem[] = defaultGen
                  ? defaultGen.call(chart.legend, chart)
                  : chart.data.datasets.map((ds, index) => ({
                      text: ds.label ?? '',
                      hidden: !chart.isDatasetVisible(index),
                      datasetIndex: index,
                    }));
                return items.map((item) => {
                  const stroke =
                    typeof item.datasetIndex === 'number'
                      ? (datasetStrokeColors[item.datasetIndex] ?? textPrimaryRgb)
                      : textPrimaryRgb;
                  return {
                    ...item,
                    fillStyle: stroke,
                    strokeStyle: stroke,
                    fontColor: textPrimaryRgb,
                    pointStyle: 'circle' as const,
                    lineWidth: 2,
                  };
                });
              },
            },
          },
          tooltip: {
            enabled: true,
            backgroundColor: tooltipBgRgb,
            titleColor: tooltipTextRgb,
            bodyColor: tooltipTextRgb,
            footerColor: tooltipTextRgb,
            borderColor: tooltipBorderRgb,
            borderWidth: 1,
            multiKeyBackground: tooltipBgRgb,
            cornerRadius: 8,
            padding: 10,
            caretSize: 6,
            caretPadding: 6,
            boxWidth: 10,
            boxHeight: 10,
            boxPadding: 6,
            titleMarginBottom: 6,
            bodySpacing: 5,
            footerMarginTop: 8,
            titleFont: { family: fontFamily, size: 12, weight: 'bold' },
            bodyFont: { family: fontFamily, size: 12 },
            footerFont: { family: fontFamily, size: 12, weight: 'bold' },
            ...(stacked
              ? {
                  itemSort: (a, b) => b.datasetIndex - a.datasetIndex,
                }
              : {}),
            callbacks: {
              labelColor: (context) => {
                const stroke = datasetStrokeColors[context.datasetIndex] ?? textPrimaryRgb;
                return {
                  borderColor: stroke,
                  backgroundColor: stroke,
                  borderWidth: 1,
                  borderRadius: 2,
                };
              },
              label: (context) => {
                const value = context.parsed.y;
                const formatted =
                  value === null || Number.isNaN(value)
                    ? '—'
                    : Number.isInteger(value)
                      ? value.toLocaleString()
                      : value.toLocaleString(undefined, { maximumFractionDigits: 2 });
                const unit = datasetUnits[context.datasetIndex] ?? '';
                return `${context.dataset.label}: ${formatted}${unit}`;
              },
              ...(stacked
                ? {
                    footer: (items) => {
                      const total = items.reduce((sum, item) => {
                        const val = item.parsed.y;
                        return sum + (val === null || Number.isNaN(val) ? 0 : val);
                      }, 0);
                      const formatted = Number.isInteger(total)
                        ? total.toLocaleString()
                        : total.toLocaleString(undefined, { maximumFractionDigits: 2 });
                      const unit = datasetUnits[0] ?? yAxisUnit;
                      return `Total: ${formatted}${unit}`;
                    },
                  }
                : {}),
            },
          },
        },
        scales: {
          x: {
            stacked: stacked && chartType === 'bar',
            ticks: {
              color: axisTextRgb,
              padding: 8,
              autoSkip: true,
              autoSkipPadding: 18,
              maxTicksLimit: 6,
              maxRotation: 0,
              font: { family: fontFamily, size: 11 },
            },
            grid: {
              color: gridColor,
              drawTicks: false,
            },
            border: {
              color: outlineRgb,
            },
          },
          y: {
            stacked,
            beginAtZero: true,
            suggestedMax: effectiveSuggestedMax,
            ticks: {
              color: axisTextRgb,
              padding: 8,
              maxTicksLimit: 5,
              ...(integerTicks ? { precision: 0 } : {}),
              font: { family: fontFamily, size: 11 },
              callback: (val) => `${val}${yAxisUnit}`,
            },
            grid: {
              color: gridColor,
              drawTicks: false,
            },
            border: {
              color: outlineRgb,
            },
          },
        },
      },
    };
  }

  private detectDarkMode(): boolean {
    if (this.themeService) {
      return this.themeService.effectiveTheme() === 'dark';
    }
    if (typeof document !== 'undefined') {
      const attr = document.documentElement.getAttribute('data-theme');
      if (attr === 'dark') {
        return true;
      }
      if (attr === 'light') {
        return false;
      }
    }
    if (typeof window !== 'undefined' && window.matchMedia) {
      return window.matchMedia('(prefers-color-scheme: dark)').matches;
    }
    return false;
  }

  private createVarLookup(): (name: string) => string {
    if (typeof document === 'undefined') {
      return () => '';
    }
    const docStyle = document.documentElement.style;
    const computed =
      typeof getComputedStyle === 'function' ? getComputedStyle(document.documentElement) : null;
    return (name: string): string => {
      const inline = docStyle.getPropertyValue(name)?.trim();
      if (inline) {
        return inline;
      }
      return computed?.getPropertyValue(name)?.trim() ?? '';
    };
  }
}
