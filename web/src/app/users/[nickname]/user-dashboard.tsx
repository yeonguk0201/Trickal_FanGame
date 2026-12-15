"use client";

import Image from "next/image";
import Link from "next/link";
import { useState } from "react";
import {
  ApiClientError,
  getErrorMessage,
  getUserProfile,
  getUserRuns,
} from "@/lib/api-client";
import {
  difficultyLabel,
  type CharacterProgressDto,
  type RunHistoryDto,
  type UserProfileDto,
} from "@/lib/meta-api-contract";
import { characterPortrait } from "@/lib/site-config";
import styles from "./user-dashboard.module.css";
import WalkingLoader from "@/components/walking-loader";

export default function UserDashboard({
  nickname,
  requestedPage,
  initialUser,
  initialHistory,
  initialProfileError,
  initialProfileErrorCode,
  initialHistoryError,
  initialHistoryErrorCode,
}: {
  nickname: string;
  requestedPage: string;
  initialUser: UserProfileDto | null;
  initialHistory: RunHistoryDto | null;
  initialProfileError: string | null;
  initialProfileErrorCode: string | null;
  initialHistoryError: string | null;
  initialHistoryErrorCode: string | null;
}) {
  const [user, setUser] = useState<UserProfileDto | null>(initialUser);
  const [history, setHistory] = useState<RunHistoryDto | null>(initialHistory);
  const [profileError, setProfileError] = useState<string | null>(initialProfileError);
  const [profileErrorCode, setProfileErrorCode] = useState<string | null>(initialProfileErrorCode);
  const [historyError, setHistoryError] = useState<string | null>(initialHistoryError);
  const [historyErrorCode, setHistoryErrorCode] = useState<string | null>(initialHistoryErrorCode);
  const [isLoading, setIsLoading] = useState(false);

  const loadData = async () => {
    setIsLoading(true);
    setProfileError(null);
    setProfileErrorCode(null);
    setHistoryError(null);
    setHistoryErrorCode(null);
    const [profileResult, historyResult] = await Promise.allSettled([
      getUserProfile(nickname),
      getUserRuns(nickname, requestedPage, 10),
    ]);

    if (profileResult.status === "fulfilled") {
      setUser(profileResult.value);
    } else {
      setUser(null);
      setProfileError(getErrorMessage(profileResult.reason));
      setProfileErrorCode(
        profileResult.reason instanceof ApiClientError
          ? profileResult.reason.code
          : null,
      );
    }
    if (historyResult.status === "fulfilled") {
      setHistory(historyResult.value);
    } else {
      setHistory(null);
      setHistoryError(getErrorMessage(historyResult.reason));
      setHistoryErrorCode(
        historyResult.reason instanceof ApiClientError
          ? historyResult.reason.code
          : null,
      );
    }
    setIsLoading(false);
  };

  if (isLoading) {
    return (
      <main className="status-page" aria-live="polite">
        <span className="tag outline">교주의 모험 기록</span>
        <WalkingLoader as="h1" message="기록을 불러오는 중입니다…" />
      </main>
    );
  }

  if (!user) {
    const userMissing = profileErrorCode === "USER_NOT_FOUND";
    return (
      <StatusPage
        title={userMissing ? "존재하지 않는 사용자입니다" : "사용자 기록을 불러오지 못했습니다"}
        message={profileError ?? undefined}
        action={
          userMissing ? null : <button onClick={() => void loadData()}>다시 시도</button>
        }
      />
    );
  }

  const portrait = characterPortrait(
    user.characterProgress.reduce<CharacterProgressDto | null>(
      (best, item) => (!best || item.level > best.level ? item : best), null)?.characterId ?? "erpin");
  const chartRuns = history ? [...history.runs].reverse() : [];
  const chartMax = Math.max(3, ...chartRuns.map((run) => run.reachedFloor));

  return (
    <>
      <section className="banner" data-fade>
        <Link href="/search" className={styles.backLink}>← 전적 검색</Link>
        <div className={styles.profile}>
          <div className={styles.portrait}>{portrait && <Image src={portrait} alt="" width={132} height={132} />}</div>
          <div>
            <span className="ribbon">교주의 모험 기록</span>
            <h1>{user.nickname}</h1>
            {history?.runs[0] && <p>마지막 모험 {formatDate(history.runs[0].endedAt)}</p>}
          </div>
        </div>
      </section>

      <main className="page">
        <div className="stat-tiles">
          <Stat label="플레이" value={user.stats.totalRuns} unit="회" />
          <Stat label="클리어" value={user.stats.clears} unit="회" />
          <Stat label="승률" value={user.stats.winRate.toFixed(1)} unit="%" />
          <Stat label="최고 층" value={user.stats.highestFloor} unit="층" />
          <Stat label="평균 도달 층" value={user.stats.averageFloor.toFixed(1)} unit="층" />
          <Stat label="평균 플레이 시간" value={formatPlayTime(user.stats.averagePlayTime)} />
        </div>

        <div className={styles.grid}>
          <section className="panel" aria-labelledby="progress-title">
            <h2 id="progress-title" className="section-title sm">캐릭터 진행</h2>
            {user.characterProgress.length === 0 ? (
              <EmptyState>아직 성장 기록이 없습니다. 첫 모험을 완료해 보세요.</EmptyState>
            ) : (
              <div className={styles.progressList}>
                {user.characterProgress.map((progress) => (
                  <ProgressCard key={progress.characterId} progress={progress} />
                ))}
              </div>
            )}
          </section>

          <section className="panel" aria-labelledby="record-chart-title">
            <h2 id="record-chart-title" className="section-title sm">최근 플레이 기록</h2>
            {chartRuns.length === 0 ? (
              <EmptyState>아직 저장된 모험이 없습니다.</EmptyState>
            ) : (
              <>
                <div className={styles.chart} aria-label="최근 모험별 도달 층">
                  {Array.from({ length: chartMax }, (_, index) => index + 1).map((floor) => (
                    <span key={floor} className={styles.yLabel} style={{ bottom: `${(floor / chartMax) * 100}%` }}>{floor}층</span>
                  ))}
                  <div className={styles.plot} style={{ backgroundSize: `100% ${100 / chartMax}%` }}>
                    {chartRuns.map((run, index) => (
                      <Link
                        key={run.runId}
                        href={`/runs/${run.runId}?fromPage=${history!.page}`}
                        className={styles.col}
                        aria-label={`${index + 1}번째 모험, ${run.reachedFloor}층 도달, ${run.isCleared ? "클리어" : "실패"}`}
                      >
                        <span className={styles.tip}>{run.reachedFloor}층{run.isCleared ? " 클리어" : ""} · {formatPlayTime(run.playTime)}</span>
                        {run.isCleared && <span className={styles.star} aria-hidden="true" style={{ bottom: `calc(${(run.reachedFloor / chartMax) * 100}% + 4px)` }}>★</span>}
                        <i style={{ height: `${(run.reachedFloor / chartMax) * 100}%` }} />
                        <small>{index + 1}</small>
                      </Link>
                    ))}
                  </div>
                </div>
                <div className={styles.legend}>
                  <span><i />도달 층</span><span><b>★</b> 클리어</span><span>현재 페이지 · 오래된 순 →</span>
                </div>
              </>
            )}
          </section>
        </div>

        <section className={`panel ${styles.runs}`} aria-labelledby="runs-title">
          <div className={styles.runsHead}>
            <h2 id="runs-title" className="section-title sm">모험 전적</h2>
            {history && <span className="muted">전체 {history.total}회 · 페이지당 10개</span>}
          </div>
          {historyError ? (
            <InlineError
              message={historyError}
              retry={() => void loadData()}
              firstPageHref={
                historyErrorCode === "RUN_PAGE_OUT_OF_RANGE" ||
                historyErrorCode === "VALIDATION_ERROR"
                  ? `/users/${encodeURIComponent(nickname)}?page=1`
                  : undefined
              }
            />
          ) : !history || history.runs.length === 0 ? (
            <EmptyState>아직 저장된 모험이 없습니다.</EmptyState>
          ) : (
            <ol className={styles.runList}>
              {history.runs.map((run) => {
                const runPortrait = characterPortrait(run.character.id);
                return (
                  <li key={run.runId}>
                    <Link href={`/runs/${run.runId}?fromPage=${history.page}`} className={styles.run}>
                      <span className={`tag ${run.isCleared ? "clear" : "fail"}`}>{run.isCleared ? "클리어" : "실패"}</span>
                      <span className={styles.character}>
                        {runPortrait && <Image src={runPortrait} alt="" width={30} height={30} />}
                        {run.character.name}
                        <small className={styles.difficulty}>{difficultyLabel(run.difficulty)}</small>
                      </span>
                      <span className={styles.floor}>{run.reachedFloor}층</span>
                      <span>{formatPlayTime(run.playTime)}</span>
                      <span>{run.killCount} 처치</span>
                      <time dateTime={run.endedAt}>{formatDate(run.endedAt)}</time>
                      <span className={styles.detail}>상세 →</span>
                    </Link>
                  </li>
                );
              })}
            </ol>
          )}
          {history && history.totalPages > 1 && (
            <nav className={styles.pagination} aria-label="모험 전적 페이지">
              {history.page > 1 ? (
                <Link href={`/users/${encodeURIComponent(nickname)}?page=${history.page - 1}`}>← 이전</Link>
              ) : (
                <span aria-disabled="true">← 이전</span>
              )}
              <strong>{history.page} / {history.totalPages}</strong>
              {history.page < history.totalPages ? (
                <Link href={`/users/${encodeURIComponent(nickname)}?page=${history.page + 1}`}>다음 →</Link>
              ) : (
                <span aria-disabled="true">다음 →</span>
              )}
            </nav>
          )}
        </section>
      </main>
    </>
  );
}

// Read-only: skill upgrades happen in the game, which owns the profile key.
function ProgressCard({ progress }: { progress: CharacterProgressDto }) {
  const maxLevel = progress.maxLevel ?? 19;
  const maxSkillLevel = progress.maxSkillLevel ?? 10;
  const xpPercent = progress.experienceToNextLevel === 0
    ? 100
    : Math.min(100, (progress.experience / progress.experienceToNextLevel) * 100);
  const portrait = characterPortrait(progress.characterId);

  return (
    <article className={styles.progressCard}>
      {portrait ? <Image src={portrait} alt="" width={120} height={120} /> : <span />}
      <div>
        <h3>
          {progress.characterName ?? progress.characterId}
          <span className={styles.level}>Lv.{progress.level}<small> / {maxLevel}</small></span>
        </h3>
        <div
          className={styles.xpTrack}
          role="progressbar"
          aria-label="캐릭터 경험치"
          aria-valuemin={0}
          aria-valuemax={progress.experienceToNextLevel || 1}
          aria-valuenow={progress.experienceToNextLevel === 0 ? 1 : progress.experience}
        >
          <span style={{ width: `${xpPercent}%` }} />
        </div>
        <div className={styles.xpHeader}>
          <span>경험치</span>
          <span>{progress.experience} / {progress.experienceToNextLevel || "MAX"}</span>
        </div>
        <div className={styles.skills}>
          <SkillRow label="저학년 스킬" level={progress.lowGradeSkillLevel} maxLevel={maxSkillLevel} />
          <SkillRow label="고학년 스킬" level={progress.highGradeSkillLevel} maxLevel={maxSkillLevel} />
        </div>
        <p className={styles.points}>사용 가능한 스킬 포인트 <b>{progress.skillPoints}</b></p>
      </div>
    </article>
  );
}

function SkillRow({ label, level, maxLevel }: {
  label: string;
  level: number;
  maxLevel: number;
}) {
  return (
    <div className={styles.skill}>
      <span>{label}</span>
      <strong>Lv.{level}<small> / {maxLevel}</small></strong>
    </div>
  );
}

function Stat({ label, value, unit }: { label: string; value: string | number; unit?: string }) {
  return <div className="stat"><span>{label}</span><b>{value}</b>{unit && <small>{unit}</small>}</div>;
}

function EmptyState({ children }: { children: React.ReactNode }) {
  return <div className="empty">{children}</div>;
}

function InlineError({ message, retry, firstPageHref }: {
  message: string;
  retry: () => void;
  firstPageHref?: string;
}) {
  return (
    <div className="inline-error" role="alert">
      <p>{message}</p>
      {firstPageHref ? <Link href={firstPageHref}>첫 페이지로</Link> : <button onClick={retry}>다시 시도</button>}
    </div>
  );
}

function StatusPage({ title, message, action }: {
  title: string;
  message?: string;
  action?: React.ReactNode;
}) {
  return (
    <main className="status-page">
      <span className="tag outline">교주의 모험 기록</span>
      <h1>{title}</h1>
      {message && <p>{message}</p>}
      {action}
      <Link href="/search">전적 검색으로</Link>
    </main>
  );
}

function formatPlayTime(totalSeconds: number): string {
  const roundedSeconds = Math.round(totalSeconds);
  const minutes = Math.floor(roundedSeconds / 60);
  const seconds = roundedSeconds % 60;
  return `${minutes}:${seconds.toString().padStart(2, "0")}`;
}

function formatDate(iso: string): string {
  return new Intl.DateTimeFormat("ko-KR", {
    dateStyle: "medium",
    timeStyle: "short",
    timeZone: "Asia/Seoul",
  }).format(new Date(iso));
}
