import type { Metadata } from "next";
import SearchResults, { type SearchHit } from "./search-results";
import { getErrorMessage, getUserProfile, searchUsers } from "@/lib/api-client";

export const metadata: Metadata = { title: "전적 검색" };

export default async function SearchPage({
  searchParams,
}: PageProps<"/search">) {
  const query = await searchParams;
  const rawQuery = Array.isArray(query.q) ? query.q[0] : query.q;
  const normalizedQuery = (rawQuery ?? "").trim();
  let results: SearchHit[] | null = null;
  let error: string | null = null;

  if (normalizedQuery.length === 0) {
    // The 전적 tab without a query: just the search box.
  } else if (normalizedQuery.length < 2 || normalizedQuery.length > 50) {
    error = "닉네임은 앞뒤 공백을 제외하고 2~50자로 입력해 주세요.";
  } else {
    try {
      const users = await searchUsers(normalizedQuery);
      // Search is an exact match, so this is at most a handful of profiles. A failed profile still shows the hit.
      const profiles = await Promise.allSettled(users.slice(0, 5).map((user) => getUserProfile(user.nickname)));
      results = users.map((user, index) => ({
        nickname: user.nickname,
        profile: profiles[index]?.status === "fulfilled" ? profiles[index].value : null,
      }));
    } catch (searchError) {
      error = getErrorMessage(searchError);
    }
  }

  return (
    <SearchResults
      key={normalizedQuery}
      initialQuery={normalizedQuery}
      initialResults={results}
      initialError={error}
    />
  );
}
