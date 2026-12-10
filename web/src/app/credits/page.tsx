import type { Metadata } from "next";
import PageBanner from "@/components/page-banner";
import credits from "@/lib/credits.json";
import styles from "./credits.module.css";

export const metadata: Metadata = { title: "크레딧" };

type CreditEntry = {
  title: string;
  author: string;
  source: string;
  licenseName: string;
  licenseUrl: string;
  modified: boolean;
  usage: string;
  attributionRequired: boolean;
};

// Sound credits come from the game's own list (src/lib/credits.json is a copy of
// game/Assets/Resources/Credits.json; update both together).
export default function CreditsPage() {
  const sections = credits.sections as { heading: string; entries: CreditEntry[] }[];
  return (
    <>
      <PageBanner ribbon="함께 만든 것들" title="크레딧" description="게임에 쓴 음원·글꼴과 출처예요." />
      <main className="page">
        <section className={`panel ${styles.notice}`}>
          <h2 className="section-title sm">비공식 팬게임</h2>
          <p>
            던전 앤 볼은 트릭컬 리바이브를 좋아하는 팬이 만든 비공식 팬게임입니다. 원작의 캐릭터와 세계관에 대한 권리는
            원저작권자에게 있으며, 이 게임은 원작사와 관련이 없습니다.
          </p>
        </section>

        <section className="panel">
          <h2 className="section-title sm">글꼴</h2>
          <ul className={styles.list}>
            <li><b>ONE 모바일 POP</b><span>원스토어 · 제목과 버튼</span></li>
            <li><b>Noto Sans KR</b><span>Google Fonts (SIL Open Font License 1.1) · 게임 본문</span></li>
          </ul>
        </section>

        {sections.map((section) => (
          <section className="panel" key={section.heading}>
            <h2 className="section-title sm">{section.heading}</h2>
            <ul className={styles.list}>
              {section.entries.map((entry) => (
                <li key={`${entry.source}-${entry.usage}`}>
                  <b>
                    {entry.source.startsWith("http") ? <a href={entry.source} target="_blank" rel="noreferrer">{entry.title}</a> : entry.title}
                  </b>
                  <span>
                    {entry.author}
                    {" · "}
                    {entry.licenseUrl ? <a href={entry.licenseUrl} target="_blank" rel="noreferrer">{entry.licenseName}</a> : entry.licenseName}
                    {entry.modified ? " · 수정해서 사용" : ""}
                  </span>
                  <em>{entry.usage}</em>
                </li>
              ))}
            </ul>
          </section>
        ))}
      </main>
    </>
  );
}
