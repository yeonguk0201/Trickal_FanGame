import PageBanner from "@/components/page-banner";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="모험 상세" title="불러오는 중…" />
      <main className="page" aria-busy="true">
        <p className="panel empty" role="status">모험 상세를 불러오는 중입니다…</p>
      </main>
    </>
  );
}
