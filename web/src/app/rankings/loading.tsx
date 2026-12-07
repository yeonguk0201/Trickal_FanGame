import PageBanner from "@/components/page-banner";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="HALL OF FAME" title="랭킹" />
      <main className="page" aria-busy="true">
        <p className="panel empty" role="status">랭킹을 불러오는 중입니다…</p>
      </main>
    </>
  );
}
