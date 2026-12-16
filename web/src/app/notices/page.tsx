import type { Metadata } from "next";
import Link from "next/link";
import PageBanner from "@/components/page-banner";
import { getErrorMessage, getNoticeList } from "@/lib/api-client";
import type { NoticeListDto } from "@/lib/meta-api-contract";
import { formatNoticeDate } from "@/lib/notice-date";
import styles from "./notices.module.css";

export const metadata: Metadata = { title: "공지사항" };

const PAGE_SIZE = 15;

// URL: /notices?page=2. Notices are written from /admin/notices.
export default async function NoticesPage({ searchParams }: PageProps<"/notices">) {
  const query = await searchParams;
  const rawPage = Array.isArray(query.page) ? query.page[0] : query.page;
  const pageNumber = Number(rawPage ?? 1);
  const page = Number.isInteger(pageNumber) && pageNumber > 0 ? pageNumber : 1;

  let list: NoticeListDto | null = null;
  let error: string | null = null;
  try {
    list = await getNoticeList(page, PAGE_SIZE);
  } catch (listError) {
    error = getErrorMessage(listError);
  }

  return (
    <>
      <PageBanner ribbon="던전 앤 볼 소식" title="공지사항" description="패치 내용, 점검, 알려 드릴 소식을 모아 둬요." />
      <main className="page">
        {error ? (
          <div className="inline-error" role="alert">
            <p>{error}</p>
            <Link href={page > 1 ? `/notices?page=${page}` : "/notices"}>다시 시도</Link>
          </div>
        ) : list && list.notices.length > 0 ? (
          <>
            <ul className={`panel ${styles.board}`}>
              {list.notices.map((notice) => (
                <li key={notice.id}>
                  <Link className={styles.row} href={`/notices/${notice.id}`}>
                    <span className="tag">공지</span>
                    <span className={styles.title}>{notice.title}</span>
                    <time className={styles.date} dateTime={notice.createdAt}>{formatNoticeDate(notice.createdAt)}</time>
                  </Link>
                </li>
              ))}
            </ul>
            {list.totalPages > 1 && <Pager page={list.page} totalPages={list.totalPages} />}
          </>
        ) : (
          <div className="panel empty">아직 공지가 없어요.</div>
        )}
      </main>
    </>
  );
}

function Pager({ page, totalPages }: { page: number; totalPages: number }) {
  const href = (number: number) => (number > 1 ? `/notices?page=${number}` : "/notices");
  // A window of up to 5 page numbers around the current one.
  const start = Math.max(1, Math.min(page - 2, totalPages - 4));
  const pages = Array.from({ length: Math.min(5, totalPages) }, (_, index) => start + index);
  return (
    <nav className={styles.pager} aria-label="페이지">
      {page > 1 && <Link href={href(page - 1)}>← 이전</Link>}
      {pages.map((number) => (
        <Link key={number} href={href(number)} className={number === page ? styles.on : undefined} aria-current={number === page ? "page" : undefined}>
          {number}
        </Link>
      ))}
      {page < totalPages && <Link href={href(page + 1)}>다음 →</Link>}
    </nav>
  );
}
