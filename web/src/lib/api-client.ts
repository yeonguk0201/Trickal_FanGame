import type {
  AdminFeedbackListDto,
  AdminFeedbackPostDto,
  AdminNoticeDto,
  AdminNoticeListDto,
  ApiFailure,
  ApiSuccess,
  CharacterStatisticsDto,
  ClearRankingDto,
  CreateFeedbackRequest,
  FeedbackKind,
  FeedbackListDto,
  FeedbackPostDto,
  FeedbackSummaryDto,
  FloorStatisticsDto,
  ItemStatisticsDto,
  NoticeDto,
  NoticeListDto,
  NoticeSummaryDto,
  NoticeWriteRequest,
  RankingMetaDto,
  RankingType,
  RunDetailDto,
  RunDifficultyId,
  RunHistoryDto,
  RunRankingDto,
  RunSummaryDto,
  StatisticsOverviewDto,
  UserProfileDto,
  UserSearchResultDto,
} from "./meta-api-contract";

interface RunHistoryResponse extends ApiSuccess<RunSummaryDto[]> {
  meta: { page: number; limit: number; total: number; totalPages: number };
}

interface RankingResponse<T> extends ApiSuccess<T[]> {
  meta: RankingMetaDto;
}

interface FeedbackListResponse extends ApiSuccess<FeedbackSummaryDto[]> {
  meta: { page: number; limit: number; total: number; totalPages: number };
}

interface AdminFeedbackListResponse extends ApiSuccess<AdminFeedbackPostDto[]> {
  meta: { page: number; limit: number; total: number; totalPages: number };
}

interface NoticeListResponse extends ApiSuccess<NoticeSummaryDto[]> {
  meta: { page: number; limit: number; total: number; totalPages: number };
}

interface AdminNoticeListResponse extends ApiSuccess<AdminNoticeDto[]> {
  meta: { page: number; limit: number; total: number; totalPages: number };
}

export class ApiClientError extends Error {
  constructor(
    public readonly code: string,
    message: string,
    public readonly status: number,
  ) {
    super(message);
    this.name = "ApiClientError";
  }
}

const API_URL =
  process.env.NEXT_PUBLIC_API_URL?.replace(/\/$/, "") ||
  "http://localhost:3001/api";

export async function getUserProfile(nickname: string): Promise<UserProfileDto> {
  return request<UserProfileDto>(`/users/${encodeURIComponent(nickname)}`);
}

export async function searchUsers(
  nickname: string,
): Promise<UserSearchResultDto[]> {
  return request<UserSearchResultDto[]>(
    `/users/search?q=${encodeURIComponent(nickname)}`,
  );
}

export async function getUserRuns(
  nickname: string,
  page: number | string = 1,
  limit = 20,
): Promise<RunHistoryDto> {
  const response = await requestEnvelope<RunHistoryResponse>(
    `/users/${encodeURIComponent(nickname)}/runs?page=${encodeURIComponent(page)}&limit=${limit}`,
  );
  return { runs: response.data, ...response.meta };
}

export async function getRunDetail(runId: string): Promise<RunDetailDto> {
  return request<RunDetailDto>(`/runs/${encodeURIComponent(runId)}`);
}

export async function getStatisticsOverview(): Promise<StatisticsOverviewDto> {
  return request<StatisticsOverviewDto>("/statistics");
}

export async function getCharacterStatistics(): Promise<CharacterStatisticsDto[]> {
  return request<CharacterStatisticsDto[]>("/statistics/characters");
}

export async function getItemStatistics(): Promise<ItemStatisticsDto[]> {
  return request<ItemStatisticsDto[]>("/statistics/items");
}

export async function getFloorStatistics(): Promise<FloorStatisticsDto[]> {
  return request<FloorStatisticsDto[]>("/statistics/floors");
}

// Diff-3 (D9): rankings are split by difficulty; the Backend defaults to difficulty-normal.
export async function getRankings(
  type: "most-clears",
  difficulty?: RunDifficultyId,
  limit?: number,
): Promise<{ data: ClearRankingDto[]; meta: RankingMetaDto }>;
export async function getRankings(
  type: Exclude<RankingType, "most-clears">,
  difficulty?: RunDifficultyId,
  limit?: number,
): Promise<{ data: RunRankingDto[]; meta: RankingMetaDto }>;
export async function getRankings(
  type: RankingType,
  difficulty: RunDifficultyId = "difficulty-normal",
  limit = 10,
) {
  const response = await requestEnvelope<
    RankingResponse<RunRankingDto | ClearRankingDto>
  >(
    `/rankings?type=${encodeURIComponent(type)}&difficulty=${encodeURIComponent(difficulty)}&page=1&limit=${limit}`,
  );
  return { data: response.data, meta: response.meta };
}

export async function getFeedbackList(
  kind: FeedbackKind | null,
  page: number | string = 1,
  limit = 20,
): Promise<FeedbackListDto> {
  const kindQuery = kind ? `&kind=${kind}` : "";
  const response = await requestEnvelope<FeedbackListResponse>(
    `/feedback?page=${encodeURIComponent(page)}&limit=${limit}${kindQuery}`,
  );
  return { posts: response.data, ...response.meta };
}

export async function getFeedbackPost(id: string): Promise<FeedbackPostDto> {
  return request<FeedbackPostDto>(`/feedback/${encodeURIComponent(id)}`);
}

export async function createFeedback(
  body: CreateFeedbackRequest,
): Promise<FeedbackPostDto> {
  return request<FeedbackPostDto>("/feedback", jsonInit("POST", body));
}

export async function unlockFeedback(
  id: string,
  password: string,
): Promise<FeedbackPostDto> {
  return request<FeedbackPostDto>(
    `/feedback/${encodeURIComponent(id)}/unlock`,
    jsonInit("POST", { password }),
  );
}

export async function deleteFeedback(
  id: string,
  password: string,
): Promise<{ id: string }> {
  return request<{ id: string }>(
    `/feedback/${encodeURIComponent(id)}`,
    jsonInit("DELETE", { password }),
  );
}

export async function getNoticeList(
  page: number | string = 1,
  limit = 20,
): Promise<NoticeListDto> {
  const response = await requestEnvelope<NoticeListResponse>(
    `/notices?page=${encodeURIComponent(page)}&limit=${limit}`,
  );
  return { notices: response.data, ...response.meta };
}

export async function getNotice(id: string): Promise<NoticeDto> {
  return request<NoticeDto>(`/notices/${encodeURIComponent(id)}`);
}

// Home page strip. Cached for a minute so the home stays a fast static page even while the API host is asleep:
// a failed refresh keeps the last notice. Throws on failure; the caller decides what to show.
export const LATEST_NOTICE_REVALIDATE_SECONDS = 60;

export async function getLatestNotice(): Promise<NoticeSummaryDto | null> {
  const response = await requestEnvelope<NoticeListResponse>("/notices?page=1&limit=1", {
    cache: "force-cache",
    next: { revalidate: LATEST_NOTICE_REVALIDATE_SECONDS },
    signal: AbortSignal.timeout(10_000),
  });
  return response.data[0] ?? null;
}

// Admin calls run in the browser only; the token comes from the developer, never from the build.
function adminInit(token: string, method = "GET", body?: unknown): RequestInit {
  return {
    method,
    headers: {
      Authorization: `Bearer ${token}`,
      ...(body === undefined ? {} : { "Content-Type": "application/json" }),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
    referrerPolicy: "no-referrer",
  };
}

export async function adminListFeedback(
  token: string,
  kind: FeedbackKind | null,
  page = 1,
  limit = 20,
): Promise<AdminFeedbackListDto> {
  const kindQuery = kind ? `&kind=${kind}` : "";
  const response = await requestEnvelope<AdminFeedbackListResponse>(
    `/admin/feedback?page=${page}&limit=${limit}${kindQuery}`,
    adminInit(token),
  );
  return { posts: response.data, ...response.meta };
}

export async function adminSetFeedbackHidden(
  token: string,
  id: string,
  isHidden: boolean,
): Promise<{ id: string; isHidden: boolean }> {
  return request(
    `/admin/feedback/${encodeURIComponent(id)}`,
    adminInit(token, "PATCH", { isHidden }),
  );
}

export async function adminDeleteFeedback(
  token: string,
  id: string,
): Promise<{ id: string }> {
  return request(
    `/admin/feedback/${encodeURIComponent(id)}`,
    adminInit(token, "DELETE"),
  );
}

export async function adminListNotices(
  token: string,
  page = 1,
  limit = 20,
): Promise<AdminNoticeListDto> {
  const response = await requestEnvelope<AdminNoticeListResponse>(
    `/admin/notices?page=${page}&limit=${limit}`,
    adminInit(token),
  );
  return { notices: response.data, ...response.meta };
}

export async function adminCreateNotice(
  token: string,
  body: NoticeWriteRequest,
): Promise<AdminNoticeDto> {
  return request("/admin/notices", adminInit(token, "POST", body));
}

export async function adminUpdateNotice(
  token: string,
  id: string,
  body: Partial<NoticeWriteRequest>,
): Promise<AdminNoticeDto> {
  return request(
    `/admin/notices/${encodeURIComponent(id)}`,
    adminInit(token, "PATCH", body),
  );
}

export async function adminDeleteNotice(
  token: string,
  id: string,
): Promise<{ id: string }> {
  return request(
    `/admin/notices/${encodeURIComponent(id)}`,
    adminInit(token, "DELETE"),
  );
}

function jsonInit(method: string, body: unknown): RequestInit {
  return {
    method,
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  };
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await requestEnvelope<ApiSuccess<T>>(path, init);
  return response.data;
}

async function requestEnvelope<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`${API_URL}${path}`, { cache: "no-store", ...init });
  } catch {
    throw new ApiClientError(
      "NETWORK_ERROR",
      "서버에 연결할 수 없습니다. 잠시 후 다시 시도해 주세요.",
      0,
    );
  }

  const payload = (await response.json().catch(() => null)) as
    | T
    | ApiFailure
    | null;
  if (!response.ok) {
    const failure = payload as ApiFailure | null;
    throw new ApiClientError(
      failure?.error?.code || "API_ERROR",
      failure?.error?.message || "요청을 처리하지 못했습니다.",
      response.status,
    );
  }
  if (!payload) {
    throw new ApiClientError(
      "INVALID_RESPONSE",
      "서버 응답을 읽을 수 없습니다.",
      response.status,
    );
  }
  return payload as T;
}

export function getErrorMessage(error: unknown): string {
  return error instanceof Error
    ? error.message
    : "알 수 없는 오류가 발생했습니다.";
}
