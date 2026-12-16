import type { Metadata } from "next";
import AdminNotices from "./admin-notices";

// Not linked from the site (only from /admin/feedback). Writing needs the developer's token.
export const metadata: Metadata = {
  title: "공지 관리",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};

export default function AdminNoticesPage() {
  return <AdminNotices />;
}
