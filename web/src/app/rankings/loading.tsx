import PageBanner from "@/components/page-banner";
import WalkingLoader from "@/components/walking-loader";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="HALL OF FAME" title="랭킹" />
      <main className="page" aria-busy="true">
        <div className="panel"><WalkingLoader message="랭킹을 불러오는 중입니다…" /></div>
      </main>
    </>
  );
}
