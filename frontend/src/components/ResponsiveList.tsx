import { Card, List, Table } from 'antd';
import type { TableProps } from 'antd';
import type { Key, ReactNode } from 'react';
import { useMediaQuery } from './useMediaQuery';

type ResponsiveListProps<T extends object> = {
  items: T[];
  columns: NonNullable<TableProps<T>['columns']>;
  rowKey: (item: T) => Key;
  renderCard: (item: T) => ReactNode;
  loading?: boolean;
};

export function ResponsiveList<T extends object>({
  items, columns, rowKey, renderCard, loading,
}: ResponsiveListProps<T>) {
  const showTable = useMediaQuery('(min-width: 768px)');

  if (showTable) {
    return (
      <div className="responsive-table">
        <Table<T> columns={columns} dataSource={items} rowKey={rowKey} loading={loading} pagination={false} />
      </div>
    );
  }

  return (
    <List<T>
      dataSource={items}
      rowKey={rowKey}
      loading={loading}
      renderItem={(item) => <List.Item><Card style={{ width: '100%' }}>{renderCard(item)}</Card></List.Item>}
    />
  );
}
