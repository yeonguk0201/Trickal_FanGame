"use client";

import Image from "next/image";
import Link from "next/link";
import ItemIcon from "@/components/item-icon";
import { useState } from "react";
import { ApiClientError, getErrorMessage, getRunDetail } from "@/lib/api-client";
import { difficultyLabel, type RunDetailDto } from "@/lib/meta-api-contract";
import { characterPortrait, RARITY_LABEL } from "@/lib/site-config";
import styles from "./run-detail.module.css";
import WalkingLoader from "@/components/walking-loader";


export default function RunDetail({ runId, returnPage, initialRun, initialError = null, initialErrorCode = null }: {
  runId: string;
  returnPage: string | null;
  initialRun: RunDetailDto | null;
  initialError?: string | null;
  initialErrorCode?: string | null;
}) {
  const [run, setRun] = useState<RunDetailDto | null>(initialRun);
  const [error, setError] = useState<string | null>(initialError);
  const [errorCode, setErrorCode] = useState<string | null>(initialErrorCode);
  const [loading, setLoading] = useState(false);

  const load = async () => {
    setLoading(true);
    setError(null);
    setErrorCode(null);
    try {
      setRun(await getRunDetail(runId));
    } catch (reason) {
      setRun(null);
      setError(getErrorMessage(reason));
      setErrorCode(reason instanceof ApiClientError ? reason.code : null);
    } finally {
      setLoading(false);
    }
  };

  if (loading) {
    return <main className="status-page"><WalkingLoader message="모험 상세를 불러오는 중입니다…" /></main>;
  }
  if (!run) {
    const runMissing = errorCode === "RUN_NOT_FOUND";
    return (
      <main className="status-page">
        <h1>{runMissing ? "존재하지 않는 모험입니다" : "모험을 불러오지 못했습니다"}</h1>
        <p>{error}</p>
        {!runMissing && <button onClick={() => void load()}>다시 시도</button>}
        <Link href="/search">전적 검색으로</Link>
      </main>
    );
  }

  const orderedItems = [...run.items].sort((a, b) => a.order - b.order);
  const returnHref = `/users/${encodeURIComponent(run.user.nickname)}${
    returnPage ? `?page=${returnPage}` : ""
  }`;
  const portrait = characterPortrait(run.character.id);
  return (
    <>
      <section className="banner" data-fade>
        <Link href={returnHref} className={styles.back}>← {run.user.nickname}의 전적으로</Link>
        <div className={styles.hero}>
          {portrait && <div className={styles.portrait}><Image src={portrait} alt="" width={132} height={132} /></div>}
          <div>
            <span className={`tag ${run.isCleared ? "clear" : "fail"}`}>{run.isCleared ? "클리어" : "실패"}</span>{" "}
            <span className="tag outline">난이도 {difficultyLabel(run.difficulty)}</span>
            <h1>{run.character.name}의 {run.reachedFloor}층 도전</h1>
            <p>{formatDate(run.endedAt)} · 게임 버전 {run.gameVersion}</p>
          </div>
        </div>
      </section>

      <main className="page">
        <section className={styles.metrics} aria-label="모험 요약">
          <Metric label="교주" value={run.user.nickname} />
          <Metric label="캐릭터" value={run.character.name} />
          <Metric label="결과" value={run.isCleared ? "클리어" : `실패 · ${deathLabel(run.deathReason)}`} />
          <Metric label="플레이 시간" value={formatPlayTime(run.playTime)} />
          <Metric label="도달 층" value={`${run.reachedFloor}층`} />
          <Metric label="처치 수" value={`${run.killCount}`} />
          <Metric label="행운" value={formatLuck(run.luck)} />
          <Metric label="시작 시각" value={formatDate(run.startedAt)} />
        </section>

        <section className={`panel ${styles.items}`}>
          <div className={styles.heading}>
            <h2 className="section-title sm">아이템 획득 순서</h2>
            <strong>{orderedItems.length}개</strong>
          </div>
          {orderedItems.length === 0 ? (
            <div className="empty">이 모험에서 획득한 아이템이 없습니다.</div>
          ) : (
            <ol className={styles.timeline}>
              {orderedItems.map((item) => (
                <li key={`${item.order}-${item.itemId}`}>
                  <span className={styles.order}>{item.order}</span>
                  <ItemIcon itemId={item.itemId} rarity={item.rarity} />
                  <div>
                    <h3>{item.name}</h3>
                    <p>{RARITY_LABEL[item.rarity] ?? item.rarity}</p>
                  </div>
                  <span className={styles.floor}>{item.floor}층</span>
                  <time dateTime={item.acquiredAt}>{formatTime(item.acquiredAt)}</time>
                </li>
              ))}
            </ol>
          )}
        </section>
      </main>
    </>
  );
}

function Metric({ label, value }: { label: string; value: string }) {
  return <div className="stat"><span>{label}</span><b className={styles.metricValue}>{value}</b></div>;
}

function deathLabel(reason: string | null): string {
  const labels: Record<string, string> = {
    ENEMY: "일반 적",
    BOSS: "보스",
    HAZARD: "환경 위험",
    UNKNOWN: "원인 불명",
  };
  return reason ? labels[reason] ?? reason : "원인 불명";
}

// Same sign style as the in-game stat window: 0, +n, -n. Older servers omit luck.
function formatLuck(luck: number | undefined): string {
  const value = luck ?? 0;
  return value > 0 ? `+${value}` : `${value}`;
}

function formatPlayTime(totalSeconds: number): string {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}분 ${seconds.toString().padStart(2, "0")}초`;
}

function formatDate(iso: string): string {
  return new Intl.DateTimeFormat("ko-KR", {
    dateStyle: "long",
    timeStyle: "short",
    timeZone: "Asia/Seoul",
  }).format(new Date(iso));
}

function formatTime(iso: string): string {
  return new Intl.DateTimeFormat("ko-KR", {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    timeZone: "Asia/Seoul",
  }).format(new Date(iso));
}
