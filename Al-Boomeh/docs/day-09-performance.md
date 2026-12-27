# Day 9 — The Performance Hunt

## Part 0 — Full data and tools

### The data
| Table | Rows |
|---|---|
| Order | 300,000 |
| OrderLine | 1,348,301 |
| OrderStatusHistory | 1,421,588 |

The target was about 900,000 lines. My database has about 50% more.

### The tools
1. Request-duration log: `RequestLoggingMiddleware`.
2. EF Core SQL logging: on, at `Information`.
3. Actual execution plan: SSMS, `Ctrl+M`.
4. `SET STATISTICS IO ON`: logical reads in the Messages tab.

### How I measure time
One call that I throw away, then 10 calls. I write down the median.

### Setup fixes
- The first migration, `InitialBaseline`, was empty, so a clean clone could not build the database. I replaced all the migrations with one `InitialCreate`.
- I added `Microsoft.EntityFrameworkCore.Design` 8.0.0 to the API project, so `dotnet ef` works with `--startup-project Al-Boomeh`.
- The Seeder relied on column defaults from the old migrations. I added `MarketingAllowed` and `TimeZoneId` to its `DataTable`, and `BulkCopyTimeout = 300` to the `OrderStatusHistory` insert.