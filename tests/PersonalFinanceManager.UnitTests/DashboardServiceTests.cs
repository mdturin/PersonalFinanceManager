using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PersonalFinanceManager.Application.Services;
using PersonalFinanceManager.Core.Entities;
using PersonalFinanceManager.Core.Enums;
using PersonalFinanceManager.Infrastructure.Data.Context;

namespace PersonalFinanceManager.UnitTests;

/// <summary>
/// Runs DashboardService against a real SQLite database in memory, so the
/// LINQ is translated to SQL the same way it is in the API.
/// </summary>
public sealed class DashboardServiceTests : IDisposable
{
    private const string Me = "user-1";
    private const string SomeoneElse = "user-2";

    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _context;
    private readonly DashboardService _service;
    private readonly int _year = DateTime.UtcNow.Year;

    public DashboardServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _service = new DashboardService(_context);

        Seed();
    }

    [Fact]
    public async Task GetSummaryAsync_totals_only_the_given_users_data()
    {
        var summary = await _service.GetSummaryAsync(Me);

        var values = summary.ToDictionary(m => m.Label, m => Digits(m.Value));
        Assert.Equal("1500", values["Total Balance"]);
        Assert.Equal("3000", values["Total Income"]);
        Assert.Equal("1150", values["Total Expense"]);
        Assert.Equal("1850", values["Total Saving"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetSummaryAsync_rejects_an_empty_user_id(string userId)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.GetSummaryAsync(userId));
    }

    [Fact]
    public async Task GetTopExpenseCategoriesAsync_orders_categories_by_total_spend()
    {
        var top = await _service.GetTopExpenseCategoriesAsync(Me);

        Assert.Equal(["Rent", "Food"], top.Select(m => m.Label));
    }

    [Fact]
    public async Task GetIncomeVsExpenseAsync_returns_this_years_income_and_expense()
    {
        var result = await _service.GetIncomeVsExpenseAsync(Me);

        Assert.Equal(["Income", "Expense"], result.Select(m => m.Label));
        Assert.Equal("3000", result[0].Value);
        Assert.Equal("1150", result[1].Value);
    }

    [Fact]
    public async Task GetExpenseTrendAsync_groups_this_years_expenses_by_month()
    {
        var trend = await _service.GetExpenseTrendAsync(Me);

        var byMonth = trend.ToDictionary(m => m.Label, m => m.Value);
        Assert.Equal("1000", byMonth["Jan"]);
        Assert.Equal("150", byMonth["Feb"]);
    }

    private static string Digits(string formatted) =>
        new(formatted.TakeWhile(c => c != '.').Where(char.IsDigit).ToArray());

    private void Seed()
    {
        foreach (var id in new[] { Me, SomeoneElse })
        {
            _context.Users.Add(new ApplicationUser { Id = id, UserName = id, Email = $"{id}@example.com" });
        }

        _context.Accounts.AddRange(
            new Account { Id = "acc-1", UserId = Me, Name = "Bank", CurrentBalance = 1000 },
            new Account { Id = "acc-2", UserId = Me, Name = "Cash", CurrentBalance = 500 },
            new Account { Id = "acc-3", UserId = SomeoneElse, Name = "Bank", CurrentBalance = 9999 });

        _context.Categories.AddRange(
            new Category { Id = "cat-rent", UserId = Me, Name = "Rent", Type = CategoryType.Expense },
            new Category { Id = "cat-food", UserId = Me, Name = "Food", Type = CategoryType.Expense },
            new Category { Id = "cat-other", UserId = SomeoneElse, Name = "Other", Type = CategoryType.Expense });

        _context.Transactions.AddRange(
            Tx("t1", Me, TransactionType.Income, 3000, month: 1),
            Tx("t2", Me, TransactionType.Expense, 1000, month: 1, category: "cat-rent"),
            Tx("t3", Me, TransactionType.Expense, 100, month: 2, category: "cat-food"),
            Tx("t4", Me, TransactionType.Expense, 50, month: 2, category: "cat-food"),
            Tx("t5", SomeoneElse, TransactionType.Expense, 7777, month: 1, category: "cat-other", account: "acc-3"));

        _context.SaveChanges();
    }

    private Transaction Tx(string id, string userId, TransactionType type, double amount, int month,
        string? category = null, string account = "acc-1") => new()
    {
        Id = id,
        UserId = userId,
        AccountId = account,
        CategoryId = category,
        Type = type,
        Amount = amount,
        Date = new DateTime(_year, month, 15, 0, 0, 0, DateTimeKind.Utc)
    };

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
