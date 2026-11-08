import { useState, useEffect, useCallback } from 'react';
import { DashboardStats } from '@/types/dashboard';
import { getCurrentStats, getStatsByMonth, syncCurrentStats, syncStatsByMonth } from '@/services/dashboardApi';

// Helper để lấy monthKey format MM-yyyy
const formatMonthKey = (month: number, year: number): string => {
    return `${month.toString().padStart(2, '0')}-${year}`;
};

const vietnamMonthFormat = new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Asia/Ho_Chi_Minh',
    month: 'numeric',
    year: 'numeric',
});

export const getDashboardMonthYear = () => {
    const parts = vietnamMonthFormat.formatToParts(new Date());
    return {
        month: Number(parts.find(part => part.type === 'month')?.value),
        year: Number(parts.find(part => part.type === 'year')?.value),
    };
};

export const useDashboardStats = () => {
    const { month: currentMonth, year: currentYear } = getDashboardMonthYear();

    const [selectedMonth, setSelectedMonth] = useState(currentMonth);
    const [selectedYear, setSelectedYear] = useState(currentYear);
    const [stats, setStats] = useState<DashboardStats | null>(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);

    const monthKey = formatMonthKey(selectedMonth, selectedYear);

    const fetchStats = useCallback(async () => {
        try {
            setLoading(true);
            setError(null);

            // Nếu là tháng hiện tại, dùng API không có monthKey
            const isCurrentMonth = selectedMonth === currentMonth && selectedYear === currentYear;
            const data = isCurrentMonth
                ? await getCurrentStats()
                : await getStatsByMonth(monthKey);

            setStats(data);
        } catch (err) {
            setError(err instanceof Error ? err.message : 'Failed to fetch stats');
            setStats(null);
        } finally {
            setLoading(false);
        }
    }, [monthKey, selectedMonth, selectedYear, currentMonth, currentYear]);

    const syncStats = useCallback(async () => {
        try {
            setLoading(true);
            setError(null);

            const isCurrentMonth = selectedMonth === currentMonth && selectedYear === currentYear;
            const result = isCurrentMonth
                ? await syncCurrentStats()
                : await syncStatsByMonth(monthKey);

            // POST /sync giữ JSON snake_case cũ. Các thẻ dùng cùng dữ liệu camelCase như GET /stats.
            setStats({
                id: result.monthKey,
                adminStats: { totalUsers: result.admin_stats.total_users },
                managerStats: {
                    totalDepartments: result.manager_stats.total_departments,
                    totalSalaryTemplates: result.manager_stats.total_salary_templates,
                },
                hrStats: {
                    totalEmployees: result.hr_stats.total_employees,
                    openPositions: result.hr_stats.open_positions,
                    completedAttendance: result.hr_stats.completed_attendance,
                },
            });
            return result;
        } catch (err) {
            setError(err instanceof Error ? err.message : 'Failed to sync stats');
            throw err;
        } finally {
            setLoading(false);
        }
    }, [monthKey, selectedMonth, selectedYear, currentMonth, currentYear]);

    // Fetch lại khi tháng/năm thay đổi
    useEffect(() => {
        fetchStats();
    }, [fetchStats]);

    return {
        stats,
        loading,
        error,
        selectedMonth,
        selectedYear,
        setSelectedMonth,
        setSelectedYear,
        monthKey,
        refetch: fetchStats,
        syncStats,
    };
};
