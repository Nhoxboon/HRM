namespace backend_dotnet.Repositories;

internal static class RepositoryRegistration
{
    public static IServiceCollection AddHrmRepositories(this IServiceCollection services)
    {
        services.AddScoped<HrmUnitOfWork>();
        services.AddScoped<AuthRepository>();
        services.AddScoped<UserRepository>();
        services.AddScoped<RoleRepository>();
        services.AddScoped<UserRoleRepository>();
        services.AddScoped<DepartmentRepository>();
        services.AddScoped<PositionRepository>();
        services.AddScoped<SystemConfigRepository>();
        services.AddScoped<PersonRepository>();
        services.AddScoped<CertificateRepository>();
        services.AddScoped<StaffRepository>();
        services.AddScoped<LabourAgreementRepository>();
        services.AddScoped<RecruitmentRequestRepository>();
        services.AddScoped<CandidateRepository>();
        services.AddScoped<FileRepository>();
        services.AddScoped<WorkScheduleRepository>();
        services.AddScoped<FaceRegistrationRepository>();
        services.AddScoped<PayrollCatalogRepository>();
        services.AddScoped<PayrollResultRepository>();
        services.AddScoped<PayrollCalculationRepository>();
        services.AddScoped<SalaryNotificationRepository>();
        services.AddScoped<OutboxRepository>();
        services.AddScoped<DashboardRepository>();
        return services;
    }
}
