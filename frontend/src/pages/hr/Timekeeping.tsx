import { useEffect, useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { isAxiosError } from 'axios';
import { Search, Filter, Edit, CheckCircle, Clock, XCircle } from 'lucide-react';
import { PageHeader } from '@/components/ui/page-header';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { Avatar, AvatarFallback } from '@/components/ui/avatar';
import {
  Tabs,
  TabsList,
  TabsTrigger,
} from '@/components/ui/tabs';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { TimekeepingFormModal, TimekeepingFormData } from '@/components/modals/TimekeepingFormModal';
import { useToast } from '@/hooks/use-toast';
import { useDebounce } from '@/hooks/useDebounce';
import { staffWorkScheduleApi } from '@/services/staffWorkScheduleApi';
import { TIMEKEEPING_STATUS_LABELS, type TimekeepingPeriod, type TimekeepingRow, type TimekeepingStatus } from '@/types/timekeeping';
import {
  DropdownMenu, DropdownMenuContent, DropdownMenuRadioGroup, DropdownMenuRadioItem, DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { PaginationControls } from '@/components/ui/pagination-controls';


const summaryCards = [
  { key: 'present', icon: CheckCircle, color: 'text-success' },
  { key: 'late', icon: Clock, color: 'text-warning' },
  { key: 'absent', icon: XCircle, color: 'text-destructive' },
] as const;

const statusClasses: Record<TimekeepingStatus, string> = {
  present: 'status-success',
  late: 'status-warning',
  absent: 'status-destructive',
  leave: 'status-info',
  pending: 'text-muted-foreground',
};

const vietnamTime = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit', hourCycle: 'h23',
});

function formatTime(timestamp: string | null) {
  return timestamp ? vietnamTime.format(new Date(timestamp)) : '-';
}

function toDisplayRecord(row: TimekeepingRow) {
  const [, month, day] = row.workingDate.split('-');
  const name = row.staff.displayName;
  let hours = '-';
  if (row.checkIn && row.checkOut) {
    const minutes = Math.floor((Date.parse(row.checkOut) - Date.parse(row.checkIn)) / 60_000);
    hours = `${Math.floor(minutes / 60)}g ${minutes % 60}p`;
  } else if (row.checkIn) {
    hours = 'Đang làm';
  }

  return {
    row,
    id: row.id,
    name,
    date: `${day}/${month}`,
    checkIn: formatTime(row.checkIn),
    checkOut: formatTime(row.checkOut),
    hours,
    note: row.note,
    status: row.status,
    avatar: name.trim().split(/\s+/).slice(-2).map(part => part[0]).join('').toUpperCase(),
  };
}

function editTimestamp(day: string, time: string | undefined, original: string | null) {
  if (!time) return null;
  // Giữ nguyên giây của mốc chấm công khi người dùng chỉ đổi ghi chú.
  return time === formatTime(original) ? original : `${day}T${time}:00`;
}

function errorMessage(error: unknown) {
  if (isAxiosError<{ error?: string; message?: string }>(error)) {
    return error.response?.data?.message ?? error.response?.data?.error ?? 'Không thể kết nối API chấm công.';
  }
  return 'Có lỗi xảy ra, vui lòng thử lại.';
}

export default function Timekeeping() {
  const { toast } = useToast();
  const [searchQuery, setSearchQuery] = useState('');
  const keyword = useDebounce(searchQuery.trim(), 300);
  const [activeTab, setActiveTab] = useState<TimekeepingPeriod>('today');
  const [statusFilter, setStatusFilter] = useState<TimekeepingStatus | 'all'>('all');
  const [pageIndex, setPageIndex] = useState(0);
  const [pageSize, setPageSize] = useState(10);
  const [isFormModalOpen, setIsFormModalOpen] = useState(false);
  const [selectedRecord, setSelectedRecord] = useState<TimekeepingRow | null>(null);
  const [isSaving, setIsSaving] = useState(false);

  const displaySelection = useMemo(() => selectedRecord ? toDisplayRecord(selectedRecord) : null, [selectedRecord]);
  const params = { period: activeTab, keyword, status: statusFilter === 'all' ? undefined : statusFilter, pageIndex, pageSize };
  const query = useQuery({
    queryKey: ['timekeeping', params],
    queryFn: ({ signal }) => staffWorkScheduleApi.searchTimekeeping(params, signal),
    retry: false,
  });
  const page = query.data?.page;
  const records = page?.content.map(toDisplayRecord) ?? [];
  const totalItems = page?.totalElements ?? 0;
  const totalPages = page?.totalPages ?? 0;
  const lastPage = Math.max(0, totalPages - 1);

  useEffect(() => {
    if (page && pageIndex > lastPage) setPageIndex(lastPage);
  }, [page, pageIndex, lastPage]);

  const pagination = {
    pageIndex,
    pageSize,
    totalItems,
    totalPages,
    startIndex: records.length ? pageIndex * pageSize + 1 : 0,
    endIndex: pageIndex * pageSize + records.length,
    canGoPrevious: page?.hasPrevious ?? false,
    canGoNext: page?.hasNext ?? false,
    setPageIndex,
    setPageSize: (size: number) => { setPageSize(size); setPageIndex(0); },
    goToFirstPage: () => setPageIndex(0),
    goToLastPage: () => setPageIndex(lastPage),
    goToNextPage: () => setPageIndex(pageIndex + 1),
    goToPreviousPage: () => setPageIndex(pageIndex - 1),
  };

  const handleEdit = (record: TimekeepingRow) => {
    setSelectedRecord(record);
    setIsFormModalOpen(true);
  };

  const handleFormSubmit = async (data: TimekeepingFormData) => {
    if (!selectedRecord) return;
    setIsSaving(true);
    try {
      await staffWorkScheduleApi.updateTimekeeping(selectedRecord.id, {
        checkIn: editTimestamp(selectedRecord.workingDate, data.checkIn, selectedRecord.checkIn),
        checkOut: editTimestamp(selectedRecord.workingDate, data.checkOut, selectedRecord.checkOut),
        status: data.status,
        note: data.note,
        modifiedAt: selectedRecord.modifiedAt,
      });
      toast({ title: 'Cập nhật thành công', description: `Đã cập nhật chấm công cho ${selectedRecord.staff.displayName}` });
      setIsFormModalOpen(false);
      await query.refetch();
    } catch (error) {
      toast({ title: 'Lỗi', description: errorMessage(error), variant: 'destructive' });
      if (isAxiosError(error) && error.response?.status === 409) await query.refetch();
    } finally {
      setIsSaving(false);
    }
  };

  const emptyMessage = query.isPending ? 'Đang tải dữ liệu chấm công…' :
    query.isError ? errorMessage(query.error) : 'Không tìm thấy ca làm việc.';

  return (
    <div>
      <PageHeader
        title="Chấm công"
        description="Theo dõi và quản lý chấm công nhân viên"
      />

      {/* Summary Stats */}
      <div className="grid grid-cols-3 gap-4 mb-6">
        {summaryCards.map((stat) => {
          const Icon = stat.icon;
          return (
            <Card key={stat.key}>
              <CardContent className="p-4 flex items-center gap-3">
                <Icon className={`w-8 h-8 ${stat.color}`} />
                <div>
                  <p className="text-2xl font-bold">{query.data?.summary[stat.key] ?? '—'}</p>
                  <p className="text-sm text-muted-foreground">{TIMEKEEPING_STATUS_LABELS[stat.key]}</p>
                </div>
              </CardContent>
            </Card>
          );
        })}
      </div>

      {/* Tabs and Search */}
      <div className="space-y-4 mb-6">
        <Tabs value={activeTab} onValueChange={(period) => { setActiveTab(period as TimekeepingPeriod); setPageIndex(0); }}>
          <TabsList>
            <TabsTrigger value="today">Hôm nay</TabsTrigger>
            <TabsTrigger value="week">Tuần này</TabsTrigger>
            <TabsTrigger value="month">Tháng này</TabsTrigger>
          </TabsList>
        </Tabs>

        <div className="flex flex-col sm:flex-row gap-4">
          <div className="relative flex-1 max-w-md">
            <Search className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" />
            <Input
              placeholder="Tìm kiếm nhân viên..."
              value={searchQuery}
              onChange={(e) => { setSearchQuery(e.target.value); setPageIndex(0); }}
              className="pl-9"
            />
          </div>
          <DropdownMenu>
            <DropdownMenuTrigger asChild>
              <Button variant="outline">
                <Filter className="w-4 h-4 mr-2" />
                {statusFilter === 'all' ? 'Bộ lọc' : TIMEKEEPING_STATUS_LABELS[statusFilter]}
              </Button>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end">
              <DropdownMenuRadioGroup value={statusFilter} onValueChange={(status) => {
                setStatusFilter(status as TimekeepingStatus | 'all');
                setPageIndex(0);
              }}>
                <DropdownMenuRadioItem value="all">Tất cả trạng thái</DropdownMenuRadioItem>
                {Object.entries(TIMEKEEPING_STATUS_LABELS).map(([status, label]) => (
                  <DropdownMenuRadioItem key={status} value={status}>{label}</DropdownMenuRadioItem>
                ))}
              </DropdownMenuRadioGroup>
            </DropdownMenuContent>
          </DropdownMenu>
        </div>
      </div>

      {/* Desktop Table View */}
      <Card className="hidden md:block">
        <CardContent className="p-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Nhân viên</TableHead>
                <TableHead>Ngày</TableHead>
                <TableHead>Giờ vào</TableHead>
                <TableHead>Giờ ra</TableHead>
                <TableHead>Số giờ</TableHead>
                <TableHead>Trạng thái</TableHead>
                <TableHead className="w-[50px]"></TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {records.length === 0 && <TableRow><TableCell colSpan={7} className="text-center py-6">{emptyMessage}</TableCell></TableRow>}
              {records.map((record) => {
                return (
                  <TableRow key={record.id}>
                    <TableCell>
                      <div className="flex items-center gap-3">
                        <Avatar className="h-8 w-8">
                          <AvatarFallback className="bg-hr/10 text-hr">
                            {record.avatar}
                          </AvatarFallback>
                        </Avatar>
                        <span className="font-medium">{record.name}</span>
                      </div>
                    </TableCell>
                    <TableCell>{record.date}</TableCell>
                    <TableCell>{record.checkIn}</TableCell>
                    <TableCell>{record.checkOut}</TableCell>
                    <TableCell>{record.hours}</TableCell>
                    <TableCell>
                      <Badge variant="secondary" className={statusClasses[record.status]}>
                        {TIMEKEEPING_STATUS_LABELS[record.status]}
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <Button
                        variant="ghost"
                        size="icon"
                        className="h-8 w-8"
                        onClick={() => handleEdit(record.row)}
                        title={record.row.isLocked ? 'Ca làm việc đã khóa' : 'Chỉnh sửa chấm công'}
                        aria-label={`Chỉnh sửa chấm công cho ${record.name}`}
                        disabled={record.row.isLocked}
                      >
                        <Edit className="w-4 h-4" />
                      </Button>
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          <PaginationControls {...pagination} />
        </CardContent>
      </Card>

      {/* Mobile Card View */}
      <div className="md:hidden space-y-4">
        {records.length === 0 && <p className="py-6 text-center text-muted-foreground">{emptyMessage}</p>}
        {records.map((record) => {
          return (
            <Card key={record.id}>
              <CardContent className="p-4">
                <div className="flex items-start justify-between mb-3">
                  <div className="flex items-center gap-3">
                    <Avatar className="h-10 w-10">
                      <AvatarFallback className="bg-hr/10 text-hr">
                        {record.avatar}
                      </AvatarFallback>
                    </Avatar>
                    <div>
                      <p className="font-semibold">{record.name}</p>
                      <p className="text-sm text-muted-foreground">{record.date}</p>
                    </div>
                  </div>
                  <Badge variant="secondary" className={statusClasses[record.status]}>
                    {TIMEKEEPING_STATUS_LABELS[record.status]}
                  </Badge>
                </div>
                <div className="grid grid-cols-3 gap-2 text-sm">
                  <div>
                    <p className="text-muted-foreground">Giờ vào</p>
                    <p className="font-medium">{record.checkIn}</p>
                  </div>
                  <div>
                    <p className="text-muted-foreground">Giờ ra</p>
                    <p className="font-medium">{record.checkOut}</p>
                  </div>
                  <div>
                    <p className="text-muted-foreground">Số giờ</p>
                    <p className="font-medium">{record.hours}</p>
                  </div>
                </div>
                <Button
                  variant="outline"
                  size="sm"
                  className="w-full mt-3"
                  onClick={() => handleEdit(record.row)}
                  title={record.row.isLocked ? 'Ca làm việc đã khóa' : undefined}
                  disabled={record.row.isLocked}
                >
                  <Edit className="w-4 h-4 mr-2" />
                  Chỉnh sửa
                </Button>
              </CardContent>
            </Card>
          );
        })}
        <Card>
          <PaginationControls {...pagination} />
        </Card>
      </div>

      <TimekeepingFormModal
        open={isFormModalOpen}
        onOpenChange={setIsFormModalOpen}
        record={displaySelection}
        onSubmit={handleFormSubmit}
        isLoading={isSaving}
      />
    </div>
  );
}
