import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, model, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatChipsModule } from '@angular/material/chips';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { fromDateOnly, toDateOnly } from '../../../core/api/iso-date';
import { BoardDetailDto, CardPriorities, ColumnStages } from '../../../core/models/board.models';
import { resolveBoardFeatures } from '../../../core/utils/board-features';
import {
  BoardFilterCondition,
  BoardFilterGroup,
  BoardFilterRule,
  FILTER_FIELD_GROUP_LABELS,
  FilterFieldDefinition,
  FilterFieldGroup,
  FilterLogic,
  FilterOperator,
  FilterOperatorOption,
  createEmptyFilterGroup,
  createFilterRule,
  createNestedFilterGroup,
  defaultOperatorForField,
  formatFilterGroupSummary,
  getFilterFieldDefinitions,
  hasActiveFilterGroup,
  isMultiValueOperator,
  isUnaryOperator,
} from '../../../core/utils/board-filter';

interface QuickPreset {
  readonly id: string;
  readonly label: string;
  readonly icon: string;
  readonly rule: Omit<BoardFilterRule, 'id'>;
}

const FIELD_GROUP_ORDER: readonly FilterFieldGroup[] = [
  'core',
  'people',
  'planning',
  'activity',
  'custom',
];

@Component({
  selector: 'app-board-filter-builder',
  providers: [provideNativeDateAdapter()],
  imports: [
    NgTemplateOutlet,
    MatButtonModule,
    MatButtonToggleModule,
    MatChipsModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatTooltipModule,
  ],
  templateUrl: './board-filter-builder.component.html',
  styleUrl: './board-filter-builder.component.scss',
})
export class BoardFilterBuilderComponent {
  readonly board = input.required<BoardDetailDto>();
  readonly filterGroup = model.required<BoardFilterGroup>();
  readonly totalCount = input<number>(0);
  readonly matchingCount = input<number>(0);

  readonly closed = output<void>();
  readonly clearAll = output<void>();

  protected readonly fieldDefinitions = computed<readonly FilterFieldDefinition[]>(() =>
    getFilterFieldDefinitions(this.board()),
  );

  protected readonly fieldLookup = computed<ReadonlyMap<string, FilterFieldDefinition>>(() => {
    const map = new Map<string, FilterFieldDefinition>();
    for (const def of this.fieldDefinitions()) {
      map.set(def.id, def);
    }
    return map;
  });

  protected readonly groupedFields = computed<
    readonly {
      readonly group: FilterFieldGroup;
      readonly label: string;
      readonly fields: readonly FilterFieldDefinition[];
    }[]
  >(() => {
    const all = this.fieldDefinitions();
    return FIELD_GROUP_ORDER.map((group) => ({
      group,
      label: FILTER_FIELD_GROUP_LABELS[group],
      fields: all.filter((f) => f.group === group),
    })).filter((s) => s.fields.length > 0);
  });

  protected readonly quickPresets = computed<readonly QuickPreset[]>(() => {
    const features = resolveBoardFeatures(this.board());
    const presets: QuickPreset[] = [
      {
        id: 'open',
        label: 'Open (not Done)',
        icon: 'pending_actions',
        rule: {
          kind: 'rule',
          field: 'stage',
          operator: 'is_not',
          value: String(ColumnStages.Done),
        },
      },
    ];

    if (features.dates || features.recurrence) {
      presets.push(
        {
          id: 'overdue',
          label: 'Overdue',
          icon: 'warning',
          rule: {
            kind: 'rule',
            field: 'dueState',
            operator: 'is',
            value: 'overdue',
          },
        },
        {
          id: 'dueToday',
          label: 'Due Today',
          icon: 'today',
          rule: {
            kind: 'rule',
            field: 'dueState',
            operator: 'is',
            value: 'dueToday',
          },
        },
      );
    }

    if (features.priority) {
      presets.push({
        id: 'highUrgent',
        label: 'High / Urgent',
        icon: 'priority_high',
        rule: {
          kind: 'rule',
          field: 'priority',
          operator: 'in',
          values: [String(CardPriorities.High), String(CardPriorities.Urgent)],
        },
      });
    }

    presets.push(
      {
        id: 'blocked',
        label: 'Blocked',
        icon: 'block',
        rule: {
          kind: 'rule',
          field: 'blocked',
          operator: 'is_true',
        },
      },
      {
        id: 'flagged',
        label: 'Flagged',
        icon: 'flag',
        rule: {
          kind: 'rule',
          field: 'flagged',
          operator: 'is_true',
        },
      },
    );

    if (features.assignees) {
      presets.push({
        id: 'unassigned',
        label: 'Unassigned',
        icon: 'person_off',
        rule: {
          kind: 'rule',
          field: 'assignees',
          operator: 'is_empty',
        },
      });
    }

    if (features.recurrence) {
      presets.push({
        id: 'repeating',
        label: 'Repeating',
        icon: 'autorenew',
        rule: {
          kind: 'rule',
          field: 'recurrence',
          operator: 'is',
          value: 'any',
        },
      });
    }

    return presets;
  });

  protected readonly hasAnyRules = computed(() => this.filterGroup().conditions.length > 0);
  protected readonly hasActiveRules = computed(() => hasActiveFilterGroup(this.filterGroup()));
  protected readonly expressionPreview = computed(() =>
    formatFilterGroupSummary(this.filterGroup(), this.fieldDefinitions()),
  );

  protected readonly addGroupLabel = computed(() =>
    this.filterGroup().logic === 'and' ? 'Add OR group' : 'Add AND group',
  );

  protected isPresetActive(preset: QuickPreset): boolean {
    return this.filterGroup().conditions.some(
      (cond) => cond.kind === 'rule' && this.rulesMatchPreset(cond, preset.rule),
    );
  }

  protected togglePreset(preset: QuickPreset): void {
    const root = this.filterGroup();
    const existingIndex = root.conditions.findIndex(
      (cond) => cond.kind === 'rule' && this.rulesMatchPreset(cond, preset.rule),
    );
    if (existingIndex >= 0) {
      const nextConditions = root.conditions.filter((_, idx) => idx !== existingIndex);
      this.filterGroup.set({ ...root, conditions: nextConditions });
      return;
    }
    const created = createFilterRule(
      preset.rule.field,
      preset.rule.operator,
      preset.rule.value,
      preset.rule.values,
    );
    this.filterGroup.set({ ...root, conditions: [...root.conditions, created] });
  }

  protected setRootLogic(logic: FilterLogic): void {
    if (this.filterGroup().logic === logic) {
      return;
    }
    this.filterGroup.update((g) => ({ ...g, logic }));
  }

  protected toggleRootLogic(): void {
    this.setRootLogic(this.filterGroup().logic === 'and' ? 'or' : 'and');
  }

  protected setNestedGroupLogic(groupId: string, logic: FilterLogic): void {
    this.filterGroup.update((root) => ({
      ...root,
      conditions: root.conditions.map((cond) =>
        cond.kind === 'group' && cond.id === groupId ? { ...cond, logic } : cond,
      ),
    }));
  }

  protected toggleNestedGroupLogic(groupId: string): void {
    this.filterGroup.update((root) => ({
      ...root,
      conditions: root.conditions.map((cond) =>
        cond.kind === 'group' && cond.id === groupId
          ? { ...cond, logic: cond.logic === 'and' ? 'or' : 'and' }
          : cond,
      ),
    }));
  }

  protected addRootRule(): void {
    const defaultField = this.fieldDefinitions()[0];
    const rule = createFilterRule(
      defaultField?.id ?? 'column',
      defaultOperatorForField(defaultField),
    );
    this.filterGroup.update((root) => ({
      ...root,
      conditions: [...root.conditions, rule],
    }));
  }

  protected addNestedGroup(): void {
    const root = this.filterGroup();
    const childLogic: FilterLogic = root.logic === 'and' ? 'or' : 'and';
    const defaultField =
      this.fieldDefinitions().find((f) => f.id === 'priority') ?? this.fieldDefinitions()[0];
    const group = createNestedFilterGroup(
      childLogic,
      defaultField?.id ?? 'column',
      defaultOperatorForField(defaultField),
    );
    this.filterGroup.set({
      ...root,
      conditions: [...root.conditions, group],
    });
  }

  protected addRuleToGroup(groupId: string): void {
    const defaultField =
      this.fieldDefinitions().find((f) => f.id === 'labels') ?? this.fieldDefinitions()[0];
    const rule = createFilterRule(
      defaultField?.id ?? 'column',
      defaultOperatorForField(defaultField),
    );
    this.filterGroup.update((root) => ({
      ...root,
      conditions: root.conditions.map((cond) =>
        cond.kind === 'group' && cond.id === groupId
          ? { ...cond, conditions: [...cond.conditions, rule] }
          : cond,
      ),
    }));
  }

  protected removeCondition(conditionId: string, parentGroupId?: string): void {
    this.filterGroup.update((root) => {
      if (!parentGroupId) {
        return {
          ...root,
          conditions: root.conditions.filter((cond) => cond.id !== conditionId),
        };
      }
      return {
        ...root,
        conditions: root.conditions
          .map((cond) =>
            cond.kind === 'group' && cond.id === parentGroupId
              ? {
                  ...cond,
                  conditions: cond.conditions.filter((child) => child.id !== conditionId),
                }
              : cond,
          )
          .filter((cond) => cond.kind === 'rule' || cond.conditions.length > 0),
      };
    });
  }

  protected clearRules(): void {
    this.filterGroup.set(createEmptyFilterGroup('and'));
    this.clearAll.emit();
  }

  protected onRuleFieldChange(
    rule: BoardFilterRule,
    fieldId: string,
    parentGroupId?: string,
  ): void {
    const def = this.fieldLookup().get(fieldId);
    const nextOp = defaultOperatorForField(def);
    const updated: BoardFilterRule = {
      kind: 'rule',
      id: rule.id,
      field: fieldId,
      operator: nextOp,
    };
    this.replaceRule(updated, parentGroupId);
  }

  protected onRuleOperatorChange(
    rule: BoardFilterRule,
    nextOp: FilterOperator,
    parentGroupId?: string,
  ): void {
    if (nextOp === rule.operator) {
      return;
    }

    let nextValue: string | number | boolean | null | undefined;
    let nextValues: readonly string[] | undefined;

    if (isUnaryOperator(nextOp)) {
      nextValue = undefined;
      nextValues = undefined;
    } else if (isMultiValueOperator(nextOp)) {
      if (isMultiValueOperator(rule.operator)) {
        nextValues = rule.values ?? [];
      } else if (rule.value !== null && rule.value !== undefined && String(rule.value) !== '') {
        nextValues = [String(rule.value)];
      } else {
        nextValues = [];
      }
    } else {
      if (isMultiValueOperator(rule.operator)) {
        nextValue = rule.values?.[0] ?? undefined;
      } else if (!isUnaryOperator(rule.operator)) {
        nextValue = rule.value;
      }
    }

    const updated: BoardFilterRule = {
      kind: 'rule',
      id: rule.id,
      field: rule.field,
      operator: nextOp,
      ...(nextValue !== undefined ? { value: nextValue } : {}),
      ...(nextValues !== undefined ? { values: nextValues } : {}),
    };
    this.replaceRule(updated, parentGroupId);
  }

  protected onRuleSingleValueChange(
    rule: BoardFilterRule,
    value: string | number | null,
    parentGroupId?: string,
  ): void {
    const updated: BoardFilterRule = {
      ...rule,
      value,
      values: undefined,
    };
    this.replaceRule(updated, parentGroupId);
  }

  protected onRuleMultiValueChange(
    rule: BoardFilterRule,
    values: readonly string[],
    parentGroupId?: string,
  ): void {
    const updated: BoardFilterRule = {
      ...rule,
      value: undefined,
      values,
    };
    this.replaceRule(updated, parentGroupId);
  }

  protected onRuleDateChange(
    rule: BoardFilterRule,
    date: Date | null,
    parentGroupId?: string,
  ): void {
    const iso = date && !Number.isNaN(date.getTime()) ? toDateOnly(date) : null;
    this.onRuleSingleValueChange(rule, iso, parentGroupId);
  }

  protected onRuleNumberChange(rule: BoardFilterRule, raw: string, parentGroupId?: string): void {
    const trimmed = raw.trim();
    if (trimmed === '') {
      this.onRuleSingleValueChange(rule, null, parentGroupId);
      return;
    }
    const parsed = Number(trimmed);
    if (!Number.isNaN(parsed) && Number.isFinite(parsed)) {
      this.onRuleSingleValueChange(rule, parsed, parentGroupId);
    }
  }

  protected fieldDefFor(fieldId: string): FilterFieldDefinition | undefined {
    return this.fieldLookup().get(fieldId);
  }

  protected operatorsFor(fieldId: string): readonly FilterOperatorOption[] {
    return this.fieldLookup().get(fieldId)?.operators ?? [];
  }

  protected isUnary(op: FilterOperator): boolean {
    return isUnaryOperator(op);
  }

  protected isMulti(op: FilterOperator): boolean {
    return isMultiValueOperator(op);
  }

  protected toDateValue(rule: BoardFilterRule): Date | null {
    return typeof rule.value === 'string' ? fromDateOnly(rule.value.slice(0, 10)) : null;
  }

  protected asGroup(cond: BoardFilterCondition): BoardFilterGroup | null {
    return cond.kind === 'group' ? cond : null;
  }

  protected asRule(cond: BoardFilterCondition): BoardFilterRule | null {
    return cond.kind === 'rule' ? cond : null;
  }

  private replaceRule(updated: BoardFilterRule, parentGroupId?: string): void {
    this.filterGroup.update((root) => {
      if (!parentGroupId) {
        return {
          ...root,
          conditions: root.conditions.map((cond) =>
            cond.kind === 'rule' && cond.id === updated.id ? updated : cond,
          ),
        };
      }
      return {
        ...root,
        conditions: root.conditions.map((cond) =>
          cond.kind === 'group' && cond.id === parentGroupId
            ? {
                ...cond,
                conditions: cond.conditions.map((child) =>
                  child.kind === 'rule' && child.id === updated.id ? updated : child,
                ),
              }
            : cond,
        ),
      };
    });
  }

  private rulesMatchPreset(actual: BoardFilterRule, preset: Omit<BoardFilterRule, 'id'>): boolean {
    if (actual.field !== preset.field || actual.operator !== preset.operator) {
      return false;
    }
    if (isUnaryOperator(preset.operator)) {
      return true;
    }
    if (isMultiValueOperator(preset.operator)) {
      const a = [...(actual.values ?? [])].sort();
      const b = [...(preset.values ?? [])].sort();
      return a.length === b.length && a.every((v, idx) => v === b[idx]);
    }
    return String(actual.value ?? '') === String(preset.value ?? '');
  }
}
