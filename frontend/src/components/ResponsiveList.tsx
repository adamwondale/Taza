import { Card, Empty, List, Table } from 'antd';
import type { TableProps } from 'antd';
import type { Key, ReactNode } from 'react';
import { useMediaQuery } from './useMediaQuery';

type ResponsiveListProps<T extends object> = {
  items: T[];
  columns: NonNullable<TableProps<T>['columns']>;
  rowKey: (item: T) => Key;
  renderCard: (item: T) => ReactNode;
  loading?: boolean;
  cardTestId?: string;
  rowTestId?: string;
  emptyText?: string;
};

export function ResponsiveList<T extends object>({
  items, columns, rowKey, renderCard, loading, cardTestId, rowTestId, emptyText,
}: ResponsiveListProps<T>) {
  const showTable = useMediaQuery('(min-width: 768px)');
  const locale = emptyText ? { emptyText: <Empty description={emptyText} /> } : undefined;

  if (showTable) {
    return (
      <div className="responsive-table">
        <Table<T>
          columns={columns}
          dataSource={items}
          rowKey={rowKey}
          loading={loading}
          pagination={false}
          locale={locale}
          onRow={rowTestId ? () => ({ 'data-testid': rowTestId } as React.HTMLAttributes<HTMLElement>) : undefined}
        />
      </div>
    );
  }

  return (
    <List<T>
      dataSource={items}
      rowKey={rowKey}
      loading={loading}
      locale={locale}
      renderItem={(item) => (
        <List.Item>
          <Card data-testid={cardTestId} style={{ width: '100%' }}>{renderCard(item)}</Card>
        </List.Item>
      )}
    />
  );
}
