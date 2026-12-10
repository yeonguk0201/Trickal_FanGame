"use client";

import Image from "next/image";
import Link from "next/link";
import { FormEvent, useEffect, useRef, useState, useTransition } from "react";
import { useRouter } from "next/navigation";
import PageBanner from "@/components/page-banner";
import type { UserProfileDto } from "@/lib/meta-api-contract";
import { characterPortrait } from "@/lib/site-config";
import styles from "./search.module.css";
import WalkingLoader from "@/components/walking-loader";

export type SearchHit = { nickname: string; profile: UserProfileDto | null };

export default function SearchResults({
  initialQuery,
  initialResults,
  initialError,
}: {
  initialQuery: string;
  initialResults: SearchHit[] | null;
  initialError: string | null;
}) {
  const router = useRouter();
  const [nickname, setNickname] = useState(initialQuery);
  const [isPending, startTransition] = useTransition();
  const resultHeading = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    if (initialQuery) resultHeading.current?.focus();
  }, [initialQuery, initialError, initialResults]);

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const normalized = nickname.trim();
    startTransition(() => {
      router.push(`/search?q=${encodeURIComponent(normalized)}`);
    });
  };

  return (
    <>
      <PageBanner ribbon="교주의 모험 기록" title="전적 검색">
        <form onSubmit={submit} className={styles.search} role="search" aria-busy={isPending}>
          <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="#7b4bb0" strokeWidth="2.4" strokeLinecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7" /><path d="m20 20-3.5-3.5" /></svg>
          <label htmlFor="search-nickname" className="visually-hidden">사용자 닉네임</label>
          <input
            id="search-nickname"
            value={nickname}
            onChange={(event) => setNickname(event.target.value)}
            placeholder="게임에서 등록한 닉네임"
            minLength={2}
            maxLength={50}
            autoComplete="off"
            autoFocus={!initialQuery}
          />
          <button className="btn-primary" type="submit" disabled={isPending}>
            {isPending ? "검색 중…" : "검색"}
          </button>
        </form>
        <p className={styles.hint}>닉네임은 대소문자까지 정확히 같아야 찾을 수 있어요.</p>
      </PageBanner>

      <main className="page">
        {initialQuery && (
          <section className={styles.results} aria-live="polite" aria-busy={isPending}>
            <h2 ref={resultHeading} tabIndex={-1} className="visually-hidden">검색 결과</h2>
            {isPending ? (
              <div className="panel"><WalkingLoader message="검색 결과를 불러오는 중입니다…" /></div>
            ) : initialError ? (
              <div className="inline-error" role="alert">
                <p>{initialError}</p>
                <button type="button" onClick={() => startTransition(() => router.refresh())}>다시 시도</button>
              </div>
            ) : initialResults?.length === 0 ? (
              <div className={`panel ${styles.noResult}`}>
                <Image src="/site/boss-crumb.webp" alt="" width={120} height={123} />
                <h3>‘{initialQuery}’ 교주님을 찾지 못했어요</h3>
                <p>대소문자와 띄어쓰기를 확인해 주세요. 모험을 한 번도 저장하지 않았다면 아직 기록이 없어요.</p>
              </div>
            ) : initialResults ? (
              <ul className={styles.list}>
                {initialResults.map((hit) => <ResultCard key={hit.nickname} hit={hit} />)}
              </ul>
            ) : null}
          </section>
        )}

        <div className={styles.tips}>
          <Tip num={1} title="모험이 끝나면 저장">클리어하거나 쓰러지면 결과가 서버로 보내져 여기에 쌓여요.</Tip>
          <Tip num={2} title="오프라인이어도 괜찮아요">인터넷이 끊겨도 게임은 계속되고, 다시 연결되면 밀린 기록이 올라가요.</Tip>
          <Tip num={3} title="모험 상세">각 모험의 아티팩트 획득 순서와 결과를 볼 수 있어요.</Tip>
        </div>
      </main>
    </>
  );
}

function ResultCard({ hit }: { hit: SearchHit }) {
  const href = `/users/${encodeURIComponent(hit.nickname)}`;
  const profile = hit.profile;
  // The character with the highest level stands for the player.
  const main = profile?.characterProgress.reduce<typeof profile.characterProgress[number] | null>(
    (best, item) => (!best || item.level > best.level ? item : best), null) ?? null;
  const portrait = characterPortrait(main?.characterId ?? "erpin");
  return (
    <li className={styles.result}>
      <div className={styles.portrait}>{portrait && <Image src={portrait} alt="" width={140} height={140} />}</div>
      <div>
        <h3><Link href={href}>{hit.nickname}</Link></h3>
        {profile ? (
          <div className={styles.chips}>
            <span>플레이<b>{profile.stats.totalRuns}</b></span>
            <span>클리어<b>{profile.stats.clears}</b></span>
            <span>최고 층<b>{profile.stats.highestFloor}층</b></span>
            {main && <span>{main.characterName ?? main.characterId}<b>Lv.{main.level}</b></span>}
          </div>
        ) : (
          <p className="muted">요약을 불러오지 못했어요. 전적 보기에서 다시 확인해 주세요.</p>
        )}
      </div>
      <Link className="btn-primary btn-sm" href={href} aria-label={`${hit.nickname} 전적 보기`}>전적 보기 →</Link>
    </li>
  );
}

function Tip({ num, title, children }: { num: number; title: string; children: React.ReactNode }) {
  return (
    <div className={styles.tip}>
      <span className={styles.num}>{num}</span>
      <div><h3>{title}</h3><p>{children}</p></div>
    </div>
  );
}
