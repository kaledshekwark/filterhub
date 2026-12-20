# Performance

## GET /api/products with 5,000 products

Target: under 200 ms. Measured on 2026-12-20 on the development PC (Windows 11, SQL Server 2025 Developer, API in
Release mode, client on the same machine) with the demo seed: 5,000 products, 4,792 active, 9,999 image rows.
200 requests per query, one after another, after 20 warm-up requests. Times include HTTP and JSON.

| Query | Matches | Median before | Median after | p95 before | p95 after |
|---|---|---|---|---|---|
| default (newest) | 4792 | 15.9 ms | 5.0 ms | 21.2 ms | 5.9 ms |
| last page | 4792 | 16.4 ms | 7.6 ms | 17.3 ms | 8.4 ms |
| category | 958 | 11.1 ms | 4.1 ms | 11.9 ms | 5.3 ms |
| search | 959 | 45.1 ms | 18.2 ms | 46.6 ms | 19.4 ms |
| search, few hits | 1 | 46.0 ms | 31.7 ms | 47.3 ms | 33.1 ms |
| sort by price | 4792 | 15.1 ms | 8.9 ms | 16.1 ms | 10.0 ms |
| sort by name | 4792 | 7.6 ms | 3.0 ms | 8.6 ms | 4.0 ms |
| all filters | 414 | 21.8 ms | 18.2 ms | 22.9 ms | 19.5 ms |

The first request after the API starts takes about 300 ms, before and after (JIT and EF model building).

**The rare stall.** The medians already met the target before tuning, but about one request in 2,000 took 5 to 13 seconds.
Those requests used almost no CPU; SQL Server's wait statistics showed them queueing on `RESOURCE_SEMAPHORE`, the queue
for sort and hash memory. The query reserved up to 19.9 MB per request. After tuning it reserves at most 1.4 MB, and
4,500 further requests of the query that used to stall had none over 150 ms.

**What changed**

1. `IX_ProductImages_ProductId_SortOrder` with the image columns included. To find each card's first image, SQL Server used to
   number and sort the whole image table on every request.
2. `IX_Products_CreatedAt_Id`, filtered to active products and covering the card columns. Filters and search read this narrow
   index instead of full rows with descriptions and specifications.
3. The page is picked by sorting only ids and sort keys; card details are then read for that page only. One SQL statement.

**No N+1:** a list request runs two SQL statements, one for the total and one for the page with its images, whatever the page size.

**Known limit:** search uses `LIKE '%text%'`, which has to read every active product's name. At 5,000 products that takes about
20 to 30 ms; for a much larger catalogue the next step is SQL Server full-text search.

**Repeat it:** start the API in Release mode with the demo seed, then run

```
node api/tools/measure-products.mjs http://localhost:5217 200
```
