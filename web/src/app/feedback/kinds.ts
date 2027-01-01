import type { FeedbackKind } from "@/lib/meta-api-contract";

export const KIND_SLUGS: Record<FeedbackKind, string> = { BUG: "bug", BALANCE: "balance", OPINION: "opinion" };
