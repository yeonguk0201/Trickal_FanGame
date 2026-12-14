import type { Metadata } from "next";
import Image from "next/image";
import ControlKeys from "@/components/control-keys";
import DownloadButton from "@/components/download-button";
import PageBanner from "@/components/page-banner";
import { SITE } from "@/lib/site-config";
import styles from "./download.module.css";

export const metadata: Metadata = { title: "다운로드" };

export default function DownloadPage() {
  return (
    <>
      <PageBanner ribbon="공개 베타" title="다운로드" description="무료로 받아 바로 플레이할 수 있어요." />
      <main className="page">
        <section className={styles.dl}>
          <Image className={styles.logo} src="/site/logo.webp" alt="던전 앤 볼" width={720} height={480} />
          <div>
            <h2>던전 앤 볼 <span className={styles.ver}>{SITE.versionLabel}</span></h2>
            <div className={styles.specs}>
              <span>대상 <b>{SITE.platform}</b></span>
              {SITE.downloadSize && <span>용량 <b>{SITE.downloadSize}</b></span>}
              <span>요금 <b>무료</b></span>
            </div>
          </div>
          <div className={styles.side}>
            <DownloadButton />
            <small>{SITE.downloadUrl ? "zip 파일" : "빌드를 올리면 여기서 받을 수 있어요."}</small>
          </div>
        </section>

        <div className={styles.grid}>
          <section className="panel">
            <h2 className="section-title sm">설치와 실행</h2>
            <ol className={styles.steps}>
              <li><div>zip 파일을 받아요.<small>설치 프로그램 없이 압축만 풀면 돼요.</small></div></li>
              <li><div>원하는 폴더에 압축을 풀어요.<small>바탕화면이나 문서 폴더 등 아무 곳이나 괜찮아요.</small></div></li>
              <li><div><b>{SITE.exeName}</b>를 실행해요.</div></li>
              <li><div>처음 실행하면 닉네임을 정해요.<small>이 닉네임으로 사이트에서 전적을 찾을 수 있어요.</small></div></li>
            </ol>
            <p className={styles.warn}>‘Windows의 PC 보호’ 창이 뜨면 <b>추가 정보 → 실행</b>을 눌러 주세요. 서명되지 않은 팬게임이라 뜨는 안내예요.</p>
          </section>

          <section className="panel">
            <h2 className="section-title sm">패치 노트</h2>
            <h3 className={styles.noteTitle}>{SITE.versionLabel}</h3>
            <ul className={styles.notes}>
              <li>공개 베타 시작: 요정의 숲 1~3층과 층마다 보스</li>
              <li>아티팩트·스펠·짱셈스펠·권능</li>
              <li>모험 결과 저장과 사이트 전적 연동</li>
            </ul>
            <div className={styles.reset}>
              <span className="tag outline">안내</span>
              <p>베타 기간의 전적과 랭킹은 정식 공개 때 초기화될 수 있어요. 바뀌기 전에 여기와 게임 안에서 미리 알려 드릴게요.</p>
            </div>
          </section>

          <section className={`panel ${styles.full}`} id="guide">
            <h2 className="section-title sm">플레이 가이드</h2>
            <ControlKeys className={styles.keys} rowClassName={styles.keyRow} capsClassName={styles.keycaps} extra={[{ keys: ["Esc"], label: "일시정지" }]} />

            <h3 className={styles.subTitle}>모험은 이렇게 진행돼요</h3>
            <div className={styles.flow}>
              <div><b>1. 방 정리</b>방에 들어가면 문이 잠겨요. 적을 모두 물리치면 열려요.</div>
              <div><b>2. 보상</b>보물방·상점·세계수 교단에서 아이템과 골드를 모아요.</div>
              <div><b>3. 층 보스</b>층 끝 보스를 쓰러뜨리면 다음 층으로 내려가요.</div>
              <div><b>4. 결과</b>클리어하거나 쓰러지면 경험치를 받아 캐릭터가 성장해요.</div>
            </div>

            <div className={styles.kinds}>
              <div className={styles.kind}><Image className={styles.artifact} src="/site/item-artifact.webp" alt="" width={54} height={54} /><div><b>아티팩트</b>얻으면 계속 효과가 있어요.</div></div>
              <div className={styles.kind}><Image src="/site/item-spell.webp" alt="" width={54} height={54} /><div><b>스펠</b>Shift로 쓰는 일회용 카드예요.</div></div>
              <div className={styles.kind}><Image src="/site/item-power.webp" alt="" width={54} height={54} /><div><b>권능</b>충전해 두었다가 R로 써요.</div></div>
            </div>
          </section>
        </div>
      </main>
    </>
  );
}
