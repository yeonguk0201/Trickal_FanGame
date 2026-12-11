import type { Metadata } from "next";
import AdminFeedback from "./admin-feedback";

// Not linked from the site. The page itself holds nothing secret: every post comes from the API only with the
// developer's token.
export const metadata: Metadata = {
  title: "피드백 관리",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};

export default function AdminFeedbackPage() {
  return <AdminFeedback />;
}
