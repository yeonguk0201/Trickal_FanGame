import Image from "next/image";
import Link from "next/link";
import ControlKeys from "@/components/control-keys";
import DownloadButton from "@/components/download-button";
import IntroVideo from "@/components/intro-video";
import { getLatestNotice } from "@/lib/api-client";
import type { NoticeSummaryDto } from "@/lib/meta-api-contract";
import { formatNoticeDate } from "@/lib/notice-date";
import { SITE } from "@/lib/site-config";
import styles from "./home.module.css";

// The home stays a static page refreshed at most once a minute, so the latest notice never waits on the API host
// waking up. A failed refresh keeps the last page; with no notice yet (or the API down at build) the strip is hidden.
export const revalidate = 60;

export default async function Home() {
  let latest: NoticeSummaryDto | null = null;
  try {
    latest = await getLatestNotice();
  } catch {
    latest = null;
  }

  return (
    <>
      <section className={styles.hero} data-fade>
        <div className={styles.heroInner}>
          <IntroVideo />

          <div className={styles.intro}>
            <Image className={styles.logo} src="/site/logo.webp" alt="던전 앤 볼" width={720} height={480} priority />
            <div className={styles.badges}>
              <span className={`${styles.badge} ${styles.badgeBeta}`}>공개 베타 {SITE.version}</span>
              <span className={styles.badge}>트릭컬 비공식 팬게임</span>
              <span className={styles.badge}>무료</span>
            </div>
            <h1 className={styles.tagline}>요정의 숲 던전을 내려가는<br />2D 탑다운 로그라이크</h1>
            <p className={styles.desc}>
              에르핀과 함께 방을 하나씩 정리하고, 아티팩트와 스펠을 모아 나만의 조합을 만드세요.
              매번 달라지는 층과 보스, 쌓이는 전적이 기다립니다.
            </p>
            <div className={styles.cta}>
              <DownloadButton />
              <Link className="btn-secondary" href="/download#guide">플레이 가이드</Link>
            </div>
            <p className={styles.meta}>
              <b>Windows 10/11</b>
              {SITE.downloadSize ? ` · ${SITE.downloadSize}` : ""} · 무료
            </p>
          </div>
        </div>
      </section>

      <main className={styles.main}>
        {latest && (
          <Link className={styles.notice} href={`/notices/${latest.id}`}>
            <span className="tag">공지</span>
            <p>{latest.title}</p>
            <time dateTime={latest.createdAt}>{formatNoticeDate(latest.createdAt)}</time>
          </Link>
        )}

        <h2 className="section-title">이런 게임이에요</h2>
        <div className={styles.features}>
          <article className={`card ${styles.feature}`}>
            <Image className={styles.shot} src="/site/room-combat.webp" alt="일반 방에서 적과 싸우는 장면" width={704} height={394} />
            <div className={styles.featureText}>
              <h3>방을 정리하며 내려가기</h3>
              <p>방마다 몰려오는 적을 물리치고 문을 열어 다음 방, 다음 층으로 나아가요.</p>
            </div>
          </article>
          <article className={`card ${styles.feature}`}>
            <div className={`${styles.stack} ${styles.items}`}>
              <figure className={`${styles.tile} ${styles.side} ${styles.left} ${styles.contain} ${styles.bgEpic}`}>
                <Image src="/site/item-artifact.webp" alt="아티팩트 황금 왕관" width={360} height={360} />
                <figcaption className={styles.label}>아티팩트</figcaption>
              </figure>
              <figure className={`${styles.tile} ${styles.center}`}>
                <Image src="/site/item-power.webp" alt="권능 팝핀 스타" width={315} height={420} />
                <figcaption className={styles.label}>권능</figcaption>
              </figure>
              <figure className={`${styles.tile} ${styles.side} ${styles.right}`}>
                <Image src="/site/item-spell.webp" alt="스펠 멜룬카드" width={360} height={360} />
                <figcaption className={styles.label}>스펠</figcaption>
              </figure>
            </div>
            <div className={styles.featureText}>
              <h3>아이템으로 만드는 조합</h3>
              <p>아티팩트·스펠·권능을 모아 매 모험마다 다른 전투 방식을 만들어요.</p>
            </div>
          </article>
          <article className={`card ${styles.feature}`}>
            <div className={`${styles.stack} ${styles.bosses}`} role="img" aria-label="보스 부스러기, 크레용사용, 새마음 금고">
              <Image className={`${styles.boss} ${styles.crumb}`} src="/site/boss-crumb.webp" alt="" width={626} height={640} />
              <Image className={`${styles.boss} ${styles.vault}`} src="/site/boss-saemaeum-vault.webp" alt="" width={667} height={544} />
              <Image className={`${styles.boss} ${styles.crayon}`} src="/site/boss-crayon-hero.webp" alt="" width={667} height={599} />
            </div>
            <div className={styles.featureText}>
              <h3>층 끝의 보스</h3>
              <p>층마다 기다리는 보스의 패턴을 읽고 피하며 쓰러뜨리세요.</p>
            </div>
          </article>
        </div>

        <div className={styles.split}>
          <section className="panel">
            <h2 className="section-title">기본 조작</h2>
            <ControlKeys className={styles.keys} rowClassName={styles.keyRow} capsClassName={styles.keycaps} />
            <Link className={styles.more} href="/download#guide">설치·자세한 가이드 보기 →</Link>
          </section>

          <section className={`panel ${styles.feedback}`}>
            <div>
              <h3>플레이해 보셨나요?</h3>
              <p>버그 제보, 밸런스 의견, 하고 싶은 말 무엇이든 좋아요. 로그인 없이 글을 남길 수 있고, 공개·비공개를 고를 수 있어요.</p>
              <Link className="btn-primary" href="/feedback">피드백 남기기</Link>
            </div>
            <div className={styles.records}>
              <Link href="/search">내 전적 찾기</Link>
              <Link href="/rankings">랭킹 보기</Link>
              <Link href="/statistics">전체 통계</Link>
            </div>
          </section>
        </div>
      </main>
    </>
  );
}
