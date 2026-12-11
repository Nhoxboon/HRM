using System.Data;
using backend_dotnet.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace backend_dotnet.Repositories;

public sealed class HrmUnitOfWork(HrmDbContext db)
{
    public Task<int> SaveChangesAsync(CancellationToken token) => db.SaveChangesAsync(token);

    public async Task<Transaction> BeginTransactionAsync(IsolationLevel isolation, CancellationToken token) =>
        new(await db.Database.BeginTransactionAsync(isolation, token));

    public async Task<Transaction> BeginTransactionAsync(CancellationToken token) =>
        new(await db.Database.BeginTransactionAsync(token));

    public sealed class Transaction : IAsyncDisposable
    {
        private readonly IDbContextTransaction transaction;

        internal Transaction(IDbContextTransaction transaction) => this.transaction = transaction;

        public Task CommitAsync(CancellationToken token) => transaction.CommitAsync(token);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
