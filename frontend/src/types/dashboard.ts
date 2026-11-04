// GET /dashboard/stats returns camelCase.
export interface AdminStats {
    totalUsers: number;
}

export interface ManagerStats {
    totalDepartments: number;
    totalSalaryTemplates: number;
}

export interface HrStats {
    totalEmployees: number;
    openPositions: number;
    completedAttendance: number;
}

export interface DashboardStats {
    id: string; // "MM-yyyy"
    adminStats?: AdminStats;
    managerStats?: ManagerStats;
    hrStats?: HrStats;
}

export interface DashboardSyncResponse {
    monthKey: string;
    admin_stats: { total_users: number };
    manager_stats: { total_departments: number; total_salary_templates: number };
    hr_stats: { total_employees: number; open_positions: number; completed_attendance: number };
    message: string;
}
