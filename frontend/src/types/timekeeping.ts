import type { PageResponse } from './pagination';
import type { Staff } from './staffWorkSchedule';

export const TIMEKEEPING_STATUS_LABELS = {
  present: 'Có mặt',
  late: 'Đi muộn',
  absent: 'Vắng mặt',
  leave: 'Nghỉ phép',
  pending: 'Chưa chấm công',
} as const;

export type TimekeepingStatus = keyof typeof TIMEKEEPING_STATUS_LABELS;
export type TimekeepingPeriod = 'today' | 'week' | 'month';

export interface TimekeepingRow {
  id: string;
  staff: Staff;
  workingDate: string;
  checkIn: string | null;
  checkOut: string | null;
  status: TimekeepingStatus;
  note: string | null;
  isLocked: boolean;
  modifiedAt: string;
}

export interface TimekeepingSearch {
  period: TimekeepingPeriod;
  keyword: string;
  status?: TimekeepingStatus;
  pageIndex: number;
  pageSize: number;
}

export interface TimekeepingPage {
  page: PageResponse<TimekeepingRow>;
  summary: { present: number; late: number; absent: number };
}

export interface TimekeepingUpdate {
  checkIn: string | null;
  checkOut: string | null;
  status: TimekeepingStatus;
  note?: string;
  modifiedAt: string;
}
