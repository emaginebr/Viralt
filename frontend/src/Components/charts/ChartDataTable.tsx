import { useId, type ReactNode } from 'react';
import { cn, focusRing } from '../ui/cn';

export interface ChartDataColumn<T> {
  key: string;
  header: ReactNode;
  cell: (row: T, index: number) => ReactNode;
  /** Right-aligned with tabular numbers. */
  numeric?: boolean;
  /** First cell of the row is a `<th scope="row">`. */
  rowHeader?: boolean;
}

export interface ChartDataTableProps<T> {
  /** Id of the wrapper (target of the "Ver como tabela" button `aria-controls`). */
  id?: string;
  caption: ReactNode;
  columns: ChartDataColumn<T>[];
  rows: readonly T[];
  rowKey: (row: T, index: number) => string | number;
  /**
   * `false`: the table is the screen-reader equivalent of the chart (`sr-only`, never focusable).
   * `true`: visible table, scrolling inside `max-h-96` with a sticky header.
   */
  visible: boolean;
  className?: string;
}

/**
 * Text equivalent of a chart (docs/design/campaign-detail.md §2.3, §3.8, §4.3). Not `ui/Table`:
 * that one is always a focusable region, and a focusable element inside an `sr-only` block would
 * take the keyboard focus somewhere invisible.
 */
export const ChartDataTable = <T,>({
  id, caption, columns, rows, rowKey, visible, className,
}: ChartDataTableProps<T>) => {
  const captionId = `chart-table-${useId().replace(/:/g, '')}-caption`;
  const cellAlign = (column: ChartDataColumn<T>) => (column.numeric ? 'text-right tabular-nums' : 'text-left');

  const table = (
    <table className="w-full border-collapse text-left text-sm">
      <caption id={captionId} className="sr-only">{caption}</caption>
      <thead className={cn('bg-muted', visible && 'sticky top-0 z-10')}>
        <tr>
          {columns.map((column) => (
            <th
              key={column.key}
              scope="col"
              className={cn('px-4 py-3 text-xs font-semibold uppercase tracking-wide text-muted-foreground', cellAlign(column))}
            >
              {column.header}
            </th>
          ))}
        </tr>
      </thead>
      <tbody className="divide-y divide-border">
        {rows.map((row, rowIndex) => (
          <tr key={rowKey(row, rowIndex)}>
            {columns.map((column) => {
              const cellClass = cn('px-4 py-3 align-middle', cellAlign(column));
              const content = column.cell(row, rowIndex);
              return column.rowHeader ? (
                <th key={column.key} scope="row" className={cn(cellClass, 'font-semibold text-foreground')}>{content}</th>
              ) : (
                <td key={column.key} className={cellClass}>{content}</td>
              );
            })}
          </tr>
        ))}
      </tbody>
    </table>
  );

  if (!visible) {
    return <div id={id} className={cn('sr-only', className)}>{table}</div>;
  }

  return (
    <div
      id={id}
      role="region"
      aria-labelledby={captionId}
      // Scrollable region: reachable by keyboard (WCAG 2.1.1).
      tabIndex={0}
      className={cn('max-h-96 overflow-auto overscroll-contain rounded-lg border border-border bg-surface', focusRing, className)}
    >
      {table}
    </div>
  );
};

export default ChartDataTable;
