import { WorkItemTypeDto } from '../models/board.models';
import { compareOrdinal } from './ordinal';

/**
 * Selects the default work item type when creating a root item (`parent = null`)
 * or a nested child beneath `parent`, supporting both 2-tier (`1 -> 0`) and
 * 3-tier (`2 -> 1 -> 0`) hierarchies.
 */
export function pickDefaultWorkItemTypeForParent(
  workItemTypes: readonly WorkItemTypeDto[],
  parent: { workItemTypeId?: string | null; workItemTypeHierarchyLevel?: number } | null,
): WorkItemTypeDto | null {
  const types = [...workItemTypes].sort((a, b) => compareOrdinal(a.position, b.position));
  if (types.length === 0) {
    return null;
  }

  if (!parent) {
    const topLevels = types
      .filter((t) => t.hierarchyLevel >= 1)
      .sort((a, b) => b.hierarchyLevel - a.hierarchyLevel);
    return topLevels[0] ?? types.find((t) => t.isDefault) ?? types[0];
  }

  const resolvedParentLevel =
    (parent.workItemTypeId
      ? types.find((t) => t.id === parent.workItemTypeId)?.hierarchyLevel
      : undefined) ??
    parent.workItemTypeHierarchyLevel ??
    0;

  if (resolvedParentLevel >= 1) {
    const lowerTypes = types.filter((t) => t.hierarchyLevel < resolvedParentLevel);
    if (lowerTypes.length > 0) {
      const targetLevel = Math.max(...lowerTypes.map((t) => t.hierarchyLevel));
      const tier = lowerTypes.filter((t) => t.hierarchyLevel === targetLevel);
      return (
        tier.find((t) => /^story$/i.test(t.name.trim())) ??
        tier.find((t) => /^feature$/i.test(t.name.trim())) ??
        tier.find((t) => /^task$/i.test(t.name.trim())) ??
        tier.find((t) => t.isDefault) ??
        tier[0]
      );
    }
  }

  const standardTypes = types.filter((t) => t.hierarchyLevel === 0);
  const parentType = parent.workItemTypeId
    ? types.find((t) => t.id === parent.workItemTypeId)
    : undefined;

  return (
    types.find((t) => /^sub[- ]?task$/i.test(t.name.trim())) ??
    standardTypes.find((t) => /^task$/i.test(t.name.trim())) ??
    standardTypes.find((t) => t.isDefault) ??
    parentType ??
    types[0]
  );
}
