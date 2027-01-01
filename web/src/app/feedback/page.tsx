import type { Metadata } from "next";
import type { FeedbackKind } from "@/lib/meta-api-contract";
import { KIND_SLUGS } from "./kinds";
import FeedbackBoard from "./feedback-board";

export const metadata: Metadata = { title: "피드백" };

// URL: /feedback?kind=bug&page=2. The game may open it with ?nickname=…&version=… to fill the write form.
export default async function FeedbackPage({ searchParams }: PageProps<"/feedback">) {
  const query = await searchParams;
  const first = (value: string | string[] | undefined) => (Array.isArray(value) ? value[0] : value)?.trim() || undefined;
  const kindSlug = first(query.kind);
  const kind = (Object.entries(KIND_SLUGS).find(([, slug]) => slug === kindSlug)?.[0] ?? null) as FeedbackKind | null;
  const pageNumber = Number(first(query.page) ?? 1);
  const page = Number.isInteger(pageNumber) && pageNumber > 0 ? pageNumber : 1;

  return (
    <FeedbackBoard
      kind={kind}
      key={`${kind}:${page}`}
      page={page}
      prefill={{ nickname: first(query.nickname)?.slice(0, 20), gameVersion: first(query.version)?.slice(0, 32) }}
    />
  );
}
