import Link from "next/link";

export default function SiteFooter() {
  return (
    <footer>
      <div className="inner">
        <span>던전 앤 볼은 트릭컬 비공식 팬게임입니다. 원작의 권리는 원저작권자에게 있습니다.</span>
        <nav aria-label="사이트 정보">
          <Link href="/download">다운로드</Link>
          <Link href="/credits">크레딧</Link>
          <Link href="/feedback">피드백</Link>
          <Link href="/notices">공지사항</Link>
        </nav>
      </div>
    </footer>
  );
}
