// Times GET /api/products from the client's side, one request after another.
// Usage: node api/tools/measure-products.mjs [baseUrl] [requestsPerQuery]
const base = process.argv[2] ?? "http://localhost:5217";
const count = Number(process.argv[3] ?? 200);

const queries = {
  "default (newest)": "",
  "last page": "?page=240",
  "category": "?categorySlug=filter-pitchers",
  "search": "?q=RO%20System",
  "search, few hits": "?q=FH-4321",
  "sort by price": "?sort=price_asc",
  "sort by name": "?sort=name",
  "all filters": "?q=filter&categorySlug=whole-house-filters&minPrice=100&maxPrice=500&sort=price_desc",
};

const at = (sorted, p) => sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * p))].toFixed(1);
const request = async (query) => {
  const started = performance.now();
  const response = await fetch(`${base}/api/products${query}`);
  const body = await response.json();
  if (!response.ok) throw new Error(`${query}: ${response.status}`);
  return { ms: performance.now() - started, total: body.total };
};

const cold = await request("");
console.log(`First request after start: ${cold.ms.toFixed(1)} ms\n`);
console.log("| Query | Matches | Median ms | p95 ms | Max ms |\n|---|---|---|---|---|");
for (const [name, query] of Object.entries(queries)) {
  for (let i = 0; i < 20; i++) await request(query); // warm-up, not counted
  const times = [];
  let total;
  for (let i = 0; i < count; i++) {
    const result = await request(query);
    times.push(result.ms);
    total = result.total;
  }
  times.sort((a, b) => a - b);
  console.log(`| ${name} | ${total} | ${at(times, 0.5)} | ${at(times, 0.95)} | ${times.at(-1).toFixed(1)} |`);
}
