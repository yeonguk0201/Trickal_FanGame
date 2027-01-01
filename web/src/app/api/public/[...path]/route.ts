import {
  ApiClientError, getCharacterStatistics, getFeedbackList, getFloorStatistics,
  getItemStatistics, getStatisticsOverview,
} from "@/lib/api-client";

// Keep Render's HTTP status and Retry-After visible even for upstream errors without CORS.
const statistics = new Map<string, () => Promise<unknown>>([
  ["statistics", getStatisticsOverview],
  ["statistics/characters", getCharacterStatistics],
  ["statistics/items", getItemStatistics],
  ["statistics/floors", getFloorStatistics],
]);

export async function GET(request: Request, context: RouteContext<"/api/public/[...path]">) {
  const path = (await context.params).path.join("/");
  const headers = new Headers({ "Cache-Control": "no-store" });
  try {
    const read = statistics.get(path);
    if (read) {
      const data = await read();
      if (data == null) throw new Error("Missing statistics");
      headers.set("Cache-Control", "public, max-age=0, s-maxage=60");
      return Response.json({ success: true, data }, { headers });
    }
    if (path !== "feedback") return new Response(null, { status: 404, headers });
    const query = new URL(request.url).searchParams;
    const kind = query.get("kind");
    const page = Number(query.get("page"));
    const limit = Number(query.get("limit"));
    if ((kind !== null && kind !== "BUG" && kind !== "BALANCE" && kind !== "OPINION")
      || !Number.isInteger(page) || page < 1 || page > 1_000_000
      || !Number.isInteger(limit) || limit < 1 || limit > 50) {
      return new Response(null, { status: 400, headers });
    }
    const { posts, ...meta } = await getFeedbackList(kind, page, limit);
    return Response.json({ success: true, data: posts, meta }, { headers });
  } catch (error) {
    if (!(error instanceof ApiClientError)) return new Response(null, { status: 502, headers });
    if (error.retryAfterMs) headers.set("Retry-After", String(Math.ceil(error.retryAfterMs / 1000)));
    const { code, message, status } = error;
    return Response.json({ success: false, error: { code, message } }, {
      status: status >= 400 ? status : 502, headers,
    });
  }
}
