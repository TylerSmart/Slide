export interface CsvColumnMapping {
  readonly titleColumn: string;
  readonly descriptionColumn?: string | null;
  readonly columnNameColumn?: string | null;
  readonly priorityColumn?: string | null;
  readonly dueDateColumn?: string | null;
  readonly startDateColumn?: string | null;
  readonly storyPointsColumn?: string | null;
  readonly labelsColumn?: string | null;
}

export interface ImportBoardCsvRequest {
  readonly csvContent: string;
  readonly mapping: CsvColumnMapping;
  readonly defaultColumnId?: string | null;
  readonly createMissingColumns?: boolean;
  readonly createMissingLabels?: boolean;
}

export interface CsvImportResultDto {
  readonly importedCardCount: number;
  readonly createdColumnCount: number;
  readonly createdLabelCount: number;
  readonly skippedRowCount: number;
  readonly warnings: readonly string[];
}

export interface ImportBoardJsonRequest {
  readonly backup: unknown;
  readonly titleOverride?: string | null;
  readonly keyPrefixOverride?: string | null;
  readonly folderId?: string | null;
}
