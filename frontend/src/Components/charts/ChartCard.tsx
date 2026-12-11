import { useState, type ReactNode } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faChartColumn, faTable } from '@fortawesome/free-solid-svg-icons';
import { Card, CardContent, CardHeader } from '../ui/Card';
import { Button } from '../ui/Button';

export interface ChartCardProps {
  /** Prefix of the ids: `{id}-title`, `{id}-desc`, `{id}-table`. */
  id: string;
  title: string;
  /** Subtitle (total, period, best item…). */
  description?: ReactNode;
  busy?: boolean;
  /**
   * Chart and its equivalent table (rendered with `visible` and the `{id}-table` id). Given
   * together: the "Ver como tabela" button only exists when there is data.
   */
  chart?: ReactNode;
  renderTable?: (props: { id: string; visible: boolean }) => ReactNode;
  showTableLabel: string;
  showChartLabel: string;
  /** Content without data: skeleton, empty state or error. */
  children?: ReactNode;
}

/**
 * Common frame of the performance charts (docs/design/campaign-detail.md §2.3): title `h2`,
 * subtitle, "Ver como tabela" ↔ "Ver como gráfico". With the chart visible the table stays in the
 * DOM as `sr-only`; with the table visible the chart leaves the DOM.
 */
export const ChartCard = ({
  id, title, description, busy = false, chart, renderTable, showTableLabel, showChartLabel, children,
}: ChartCardProps) => {
  const [tableVisible, setTableVisible] = useState(false);
  const titleId = `${id}-title`;
  const descId = `${id}-desc`;
  const tableId = `${id}-table`;
  const hasData = chart !== undefined && renderTable !== undefined;

  return (
    <Card
      as="section"
      aria-labelledby={titleId}
      aria-describedby={description ? descId : undefined}
      aria-busy={busy || undefined}
      className="min-w-0"
    >
      <CardHeader>
        <div className="min-w-0 flex-1">
          <h2 id={titleId} className="font-display text-xl font-bold text-foreground">{title}</h2>
          {description && <div id={descId} className="mt-1 flex flex-col gap-0.5 text-sm text-muted-foreground">{description}</div>}
        </div>
        {hasData && (
          <Button
            variant="ghost"
            size="sm"
            aria-expanded={tableVisible}
            aria-controls={tableId}
            onClick={() => setTableVisible((visible) => !visible)}
            leftIcon={<FontAwesomeIcon icon={tableVisible ? faChartColumn : faTable} aria-hidden="true" />}
          >
            {tableVisible ? showChartLabel : showTableLabel}
          </Button>
        )}
      </CardHeader>
      <CardContent>
        {hasData ? (
          <>
            {!tableVisible && chart}
            {renderTable?.({ id: tableId, visible: tableVisible })}
          </>
        ) : children}
      </CardContent>
    </Card>
  );
};

export default ChartCard;
