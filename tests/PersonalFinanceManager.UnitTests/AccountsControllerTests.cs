using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PersonalFinanceManager.API.Controllers;
using PersonalFinanceManager.Application.DTOs;
using PersonalFinanceManager.Core.Entities;
using PersonalFinanceManager.Core.Enums;
using PersonalFinanceManager.Infrastructure.Data.Context;

namespace PersonalFinanceManager.UnitTests;

/// <summary>
/// Runs AccountsController against SQLite in memory. SQLite completes async
/// calls synchronously, so <see cref="TrulyAsyncQueries"/> makes every query
/// yield first, the way a server database does.
/// </summary>
public sealed class AccountsControllerTests : IDisposable
{
    private const string Me = "user-1";

    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _context;
    private readonly AccountsController _controller;

    public AccountsControllerTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(_connection)
                .AddInterceptors(new TrulyAsyncQueries())
                .Options);
        _context.Database.EnsureCreated();
        _controller = new AccountsController(_context)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, Me)]))
                }
            }
        };

        Seed();
    }

    [Fact]
    public async Task GetAccountsSummary_runs_one_query_at_a_time_on_the_shared_context()
    {
        var result = await _controller.GetAccountsSummary();

        var ok = Assert.IsType<OkObjectResult>(result);
        var metrics = Assert.IsAssignableFrom<IEnumerable<MetricModel>>(ok.Value).ToList();
        Assert.Equal(
            ["Total Balance", "Monthly Cash Flow", "Credit Utilization", "Connected institutions"],
            metrics.Select(m => m.Label));
        Assert.Equal("Across 2 accounts", metrics[0].Helper);
        Assert.Equal("New activity this month", metrics[1].Helper);
        Assert.Equal("Used 250 of 1000", metrics[2].Helper);
        Assert.Equal("2", metrics[3].Value);
    }

    private void Seed()
    {
        _context.Users.Add(new ApplicationUser { Id = Me, UserName = Me, Email = $"{Me}@example.com" });

        _context.Accounts.AddRange(
            new Account { Id = "acc-1", UserId = Me, Name = "Bank", Institution = "Bank A", CurrentBalance = 1000 },
            new Account
            {
                Id = "acc-2", UserId = Me, Name = "Card", Institution = "Bank B",
                Type = AccountType.CreditCard, CurrentBalance = -250, CreditLimit = 1000
            });

        _context.Transactions.Add(new Transaction
        {
            Id = "t1", UserId = Me, AccountId = "acc-1",
            Type = TransactionType.Income, Amount = 3000, Date = DateTime.UtcNow
        });

        _context.SaveChanges();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private sealed class TrulyAsyncQueries : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken);
            return result;
        }
    }
}
