import type { Metadata } from "next";
import Link from "next/link";
import NoticeBody from "@/components/notice-body";
import PageBanner from "@/components/page-banner";
import { ApiClientError, getErrorMessage, getNotice } from "@/lib/api-client";
import type { NoticeDto } from "@/lib/meta-api-contract";
import { formatNoticeDate } from "@/lib/notice-date";
import styles from "../notices.module.css";

export const metadata: Metadata = { title: "공지사항" };

export default async function NoticePage({ params }: PageProps<"/notices/[id]">) {
  const { id } = await params;
  let notice: NoticeDto | null = null;
  let error: string | null = null;
  try {
    notice = await getNotice(id);
  } catch (loadError) {
    error = loadError instanceof ApiClientError && loadError.status === 404
      ? "없거나 내려간 공지예요."
      : getErrorMessage(loadError);
  }

  const edited = notice && formatNoticeDate(notice.updatedAt) !== formatNoticeDate(notice.createdAt);

  return (
    <>
      <PageBanner ribbon="공지사항" title={notice?.title ?? "공지사항"} />
      <main className="page">
        {notice ? (
          <article className={`panel ${styles.article}`}>
            <p className={styles.meta}>
              <time dateTime={notice.createdAt}>{formatNoticeDate(notice.createdAt)}</time>
              {edited && <span>· 고침 {formatNoticeDate(notice.updatedAt)}</span>}
            </p>
            <NoticeBody className={styles.body} text={notice.body} />
          </article>
        ) : (
          <div className="inline-error" role="alert">
            <p>{error}</p>
          </div>
        )}
        <p className={styles.back}><Link className="btn-ghost btn-sm" href="/notices">← 공지 목록</Link></p>
      </main>
    </>
  );
}
