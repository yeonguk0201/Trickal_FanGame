"use client";

import Image from "next/image";
import Link from "next/link";
import { useState } from "react";
import PageBanner from "@/components/page-banner";
import { getErrorMessage, getRankings } from "@/lib/api-client";
import {
  DEFAULT_RUN_DIFFICULTY,
  RUN_DIFFICULTIES,
  type ClearRankingDto,
  type RunDifficultyId,
  type RunRankingDto,
} from "@/lib/meta-api-contract";
import { characterPortrait } from "@/lib/site-config";
import styles from "./rankings.module.css";
import WalkingLoader from "@/components/walking-loader";

export type RankingState = {
  highest: RunRankingDto[] | null;
  fastest: RunRankingDto[] | null;
  clears: ClearRankingDto[] | null;
  errors: Partial<Record<"highest" | "fastest" | "clears", string>>;
};

type TabKey = "highest" | "fastest" | "clears";

// One display row for both ranking shapes.
type Row = { key: string; rank: number; nickname: string; sub: string; value: string; runId?: string; characterId?: string };

const TABS: { key: TabKey; label: string; rule?: string }[] = [
  { key: "highest", label: "최고 도달 층" },
  { key: "fastest", label: "클리어 타임", rule: "클리어한 모험 중 빠른 시간 순" },
  { key: "clears", label: "클리어 횟수", rule: "클리어 수가 많은 순 · 같으면 총 플레이가 적은 순" },
];

const emptyState: RankingState = { highest: null, fastest: null, clears: null, errors: {} };

export default function RankingsDashboard({ initialState }: { initialState: RankingState }) {
  const [state, setState] = useState<RankingState>(initialState);
  const [loading, setLoading] = useState(false);
  const [tab, setTab] = useState<TabKey>("highest");
  // Diff-3 (D9): each difficulty has its own ranking; the page opens on 기본.
  const [difficulty, setDifficulty] = useState<RunDifficultyId>(DEFAULT_RUN_DIFFICULTY);

  const load = async (target: RunDifficultyId = difficulty) => {
    setLoading(true);
    setDifficulty(target);
    const [highest, fastest, clears] = await Promise.allSettled([
      getRankings("highest-floor", target),
      getRankings("fastest-clear", target),
      getRankings("most-clears", target),
    ]);
    const next: RankingState = { ...emptyState, errors: {} };
    if (highest.status === "fulfilled") next.highest = highest.value.data;
    else next.errors.highest = getErrorMessage(highest.reason);
    if (fastest.status === "fulfilled") next.fastest = fastest.value.data;
    else next.errors.fastest = getErrorMessage(fastest.reason);
    if (clears.status === "fulfilled") next.clears = clears.value.data;
    else next.errors.clears = getErrorMessage(clears.reason);
    setState(next);
    setLoading(false);
  };

  if (loading) {
    return (
      <main className="status-page" aria-live="polite">
        <span className="tag outline">HALL OF FAME</span>
        <WalkingLoader as="h1" message="랭킹을 불러오는 중입니다…" />
      </main>
    );
  }
  if (Object.keys(state.errors).length === 3) {
    return <Status title="랭킹을 불러오지 못했습니다" message={state.errors.highest} action={<button onClick={() => void load()}>다시 시도</button>} />;
  }

  const rows: Record<TabKey, Row[] | null> = {
    highest: state.highest?.map((row) => runRow(row, `${row.reachedFloor}층`, formatTime(row.playTime))) ?? null,
    fastest: state.fastest?.map((row) => runRow(row, formatTime(row.playTime), `${row.reachedFloor}층`)) ?? null,
    clears: state.clears?.map((row) => ({
      key: row.nickname, rank: row.rank, nickname: row.nickname, sub: `총 ${row.totalRuns}회 플레이`, value: `${row.clears}회`,
    })) ?? null,
  };

  return (
    <>
      <PageBanner ribbon="HALL OF FAME" title="랭킹" description="가장 위대한 볼따구" />
      <main className="page">
        <div className={styles.difficulties}>
          <div className="seg" role="group" aria-label="난이도">
            {RUN_DIFFICULTIES.map((item) => (
              <button
                key={item.id}
                type="button"
                aria-pressed={difficulty === item.id}
                className={difficulty === item.id ? "on" : undefined}
                onClick={() => { if (difficulty !== item.id) void load(item.id); }}
              >
                {item.label}
              </button>
            ))}
          </div>
        </div>
        <div className={styles.tabs}>
          <div className="seg" role="tablist" aria-label="랭킹 종류">
            {TABS.map((item) => (
              <button
                key={item.key}
                type="button"
                role="tab"
                id={`tab-${item.key}`}
                aria-selected={tab === item.key}
                aria-controls={`panel-${item.key}`}
                className={tab === item.key ? "on" : undefined}
                onClick={() => setTab(item.key)}
              >
                {item.label}
              </button>
            ))}
          </div>
        </div>
        {TABS.map((item) => (
          <section
            key={item.key}
            id={`panel-${item.key}`}
            role="tabpanel"
            aria-labelledby={`tab-${item.key}`}
            hidden={tab !== item.key}
          >
            {item.rule ? <p className={styles.rule}>{item.rule}</p> : <div className={styles.ruleGap} />}
            {state.errors[item.key] ? (
              <div className="inline-error" role="alert">
                <p>{state.errors[item.key]}</p>
                <button onClick={() => void load()}>다시 시도</button>
              </div>
            ) : (
              <Board rows={rows[item.key]} />
            )}
          </section>
        ))}
      </main>
    </>
  );
}

function runRow(row: RunRankingDto, value: string, extra: string): Row {
  return {
    key: row.runId, rank: row.rank, nickname: row.nickname, value, runId: row.runId, characterId: row.character.id,
    sub: `${row.character.name} · ${extra}`,
  };
}

function Board({ rows }: { rows: Row[] | null }) {
  if (!rows || rows.length === 0) return <div className="panel empty">표시할 랭킹 기록이 없습니다.</div>;
  const top = rows.slice(0, 3);
  const rest = rows.slice(3);
  // Podium order: 2nd, 1st, 3rd. With two or more the 1st place keeps the middle column and a missing 3rd leaves
  // its slot empty; a lone 1st place gets a single column.
  const podium = top.length === 1 ? [top[0]] : [top[1], top[0], top[2] ?? null];
  return (
    <>
      <div className={styles.podium} style={{ gridTemplateColumns: `repeat(${podium.length}, minmax(0, 1fr))`, maxWidth: podium.length * 290 }}>
        {podium.map((row, index) => row ? <Podium key={row.key} row={row} /> : <div key={`empty-${index}`} aria-hidden="true" />)}
      </div>
      {rest.length > 0 && (
        <ol className={`panel ${styles.list}`}>
          {rest.map((row) => (
            <li key={row.key} className={styles.row}>
              <span className={styles.rank} aria-label={`${row.rank}위`}>{row.rank}</span>
              <span className={styles.name}>
                <Link href={userHref(row.nickname)}>{row.nickname}</Link>
                <small>{row.sub}</small>
              </span>
              <strong className={styles.value}>{row.value}</strong>
              {row.runId ? <Link className={styles.detail} href={`/runs/${row.runId}`}>모험 상세 →</Link> : <span />}
            </li>
          ))}
        </ol>
      )}
    </>
  );
}

function Podium({ row }: { row: Row }) {
  const first = row.rank === 1;
  const portrait = characterPortrait(row.characterId ?? "erpin");
  return (
    <article className={`${styles.pod} ${first ? styles.first : ""}`}>
      {first && <Image className={styles.crown} src="/site/crown.webp" alt="" width={44} height={30} />}
      <div className={styles.avatar}>{portrait && <Image src={portrait} alt="" width={120} height={120} />}</div>
      <span className={`${styles.medal} ${styles[`m${Math.min(row.rank, 3)}`]}`} aria-label={`${row.rank}위`}>{row.rank}</span>
      <h3><Link href={userHref(row.nickname)}>{row.nickname}</Link></h3>
      <p className={styles.who}>{row.sub}</p>
      <p className={styles.podValue}>{row.value}</p>
      {row.runId && <Link className={styles.detail} href={`/runs/${row.runId}`}>모험 상세 →</Link>}
    </article>
  );
}

function userHref(nickname: string) { return `/users/${encodeURIComponent(nickname)}`; }
function Status({ title, message, action }: { title: string; message?: string; action?: React.ReactNode }) {
  return <main className="status-page"><span className="tag outline">HALL OF FAME</span><h1>{title}</h1>{message && <p>{message}</p>}{action}<Link href="/">홈으로</Link></main>;
}
function formatTime(seconds: number) { const rounded = Math.round(seconds); return `${Math.floor(rounded / 60)}:${String(rounded % 60).padStart(2, "0")}`; }
