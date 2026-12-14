"use client";

import Image from "next/image";
import Link from "next/link";
import ItemIcon from "@/components/item-icon";
import PageBanner from "@/components/page-banner";
import WalkingLoader from "@/components/walking-loader";
import { useState } from "react";
import {
  getCharacterStatistics,
  getErrorMessage,
  getFloorStatistics,
  getItemStatistics,
  getStatisticsOverview,
} from "@/lib/api-client";
import type {
  CharacterStatisticsDto,
  FloorStatisticsDto,
  ItemStatisticsDto,
  StatisticsOverviewDto,
} from "@/lib/meta-api-contract";
import { characterPortrait, ITEM_KIND_LABELS, itemKind, type ItemKind } from "@/lib/site-config";
import styles from "./statistics.module.css";

export type StatisticsState = {
  overview: StatisticsOverviewDto | null;
  characters: CharacterStatisticsDto[] | null;
  items: ItemStatisticsDto[] | null;
  floors: FloorStatisticsDto[] | null;
  errors: Partial<Record<"overview" | "characters" | "items" | "floors", string>>;
};

const emptyState: StatisticsState = {
  overview: null,
  characters: null,
  items: null,
  floors: null,
  errors: {},
};

export default function StatisticsDashboard({ initialState }: { initialState: StatisticsState }) {
  const [state, setState] = useState<StatisticsState>(initialState);
  const [loading, setLoading] = useState(false);

  const load = async () => {
    setLoading(true);
    const results = await Promise.allSettled([
      getStatisticsOverview(),
      getCharacterStatistics(),
      getItemStatistics(),
      getFloorStatistics(),
    ]);
    const keys = ["overview", "characters", "items", "floors"] as const;
    const next: StatisticsState = { ...emptyState, errors: {} };
    results.forEach((result, index) => {
      const key = keys[index];
      if (result.status === "fulfilled") {
        Object.assign(next, { [key]: result.value });
      } else {
        next.errors[key] = getErrorMessage(result.reason);
      }
    });
    setState(next);
    setLoading(false);
  };

  if (loading) {
    return (
      <main className="status-page" aria-live="polite">
        <span className="tag outline">모든 교주의 기록</span>
        <WalkingLoader as="h1" message="통계를 불러오는 중입니다…" />
      </main>
    );
  }

  const allFailed = Object.keys(state.errors).length === 4;
  if (allFailed) {
    return (
      <main className="status-page">
        <span className="tag outline">모든 교주의 기록</span>
        <h1>통계를 불러오지 못했습니다</h1>
        <p>{state.errors.overview}</p>
        <button onClick={() => void load()}>다시 시도</button>
        <Link href="/">홈으로</Link>
      </main>
    );
  }

  return (
    <>
      <PageBanner ribbon="모든 교주의 기록" title="전체 통계" description="저장된 모든 모험을 같은 기준으로 모아 봤어요." />
      <main className="page">
        {state.overview ? (
          <section aria-labelledby="overview-title">
            <h2 id="overview-title" className="visually-hidden">전체 요약</h2>
            <div className="stat-tiles">
              <Summary label="플레이" value={state.overview.totalRuns.toLocaleString("ko-KR")} unit="회" />
              <Summary label="클리어" value={state.overview.totalClears.toLocaleString("ko-KR")} unit="회" />
              <Summary label="클리어율" value={state.overview.clearRate.toFixed(1)} unit="%" />
              <Summary label="최고 도달" value={state.overview.highestReachedFloor} unit="층" />
              <Summary label="평균 도달" value={state.overview.averageReachedFloor.toFixed(1)} unit="층" />
              <Summary label="평균 시간" value={formatTime(state.overview.averagePlayTime)} />
            </div>
          </section>
        ) : <SectionError message={state.errors.overview} retry={load} />}

        <section className={styles.note} aria-labelledby="criteria-title">
          <h2 id="criteria-title" className="tag outline">기준</h2>
          <p>
            모든 비율은 저장된 모험 전체를 기준으로 계산하고, 분모가 0이면 0%로 표시해요. 아이템은 같은 모험에서 여러 번
            얻어도 1회로 셉니다. 층별 사망률과 클리어율의 분모는 그 층에 도달한 모험이에요.
          </p>
        </section>

        <div className={styles.two}>
          <StatisticsSection title="캐릭터" error={state.errors.characters} retry={load}>
            {state.characters && state.characters.length > 0 ? (
              <>
                <div className={styles.chars}>
                  {state.characters.map((item) => <CharacterCard key={item.characterId} item={item} />)}
                  {Array.from({ length: Math.max(0, 3 - state.characters.length) }, (_, index) => (
                    <div key={`soon-${index}`} className={`${styles.ch} ${styles.soon}`} aria-hidden="true">
                      <Image src="/site/erpin.webp" alt="" width={84} height={84} />
                      <h3>???</h3><p>준비 중</p>
                    </div>
                  ))}
                </div>
                <TableView>
                  <table><thead><tr><th>캐릭터</th><th>플레이</th><th>클리어율</th><th>평균 도달</th></tr></thead><tbody>{state.characters.map((item) => <tr key={item.characterId}><th>{item.characterName}</th><td>{item.totalRuns}회</td><td>{percent(item.clearRate)}</td><td>{item.averageReachedFloor.toFixed(1)}층</td></tr>)}</tbody></table>
                </TableView>
              </>
            ) : <EmptyState text="집계할 캐릭터 데이터가 없습니다." />}
          </StatisticsSection>

          <StatisticsSection title="아이템" error={state.errors.items} retry={load}>
            {state.items && state.items.length > 0 ? <ItemKindTabs items={state.items} /> : <EmptyState text="집계할 아이템 데이터가 없습니다." />}
          </StatisticsSection>
        </div>

        <StatisticsSection title="층" error={state.errors.floors} retry={load}>
          {state.floors && state.floors.length > 0 ? (
            <>
              <div className={styles.floors}>
                <FloorMetric title="도달률" description="모험 중 그 층에 들어간 비율" floors={state.floors} pick={(item) => item.reachRate} />
                <FloorMetric title="사망률" description="그 층에 들어간 모험 중 쓰러진 비율" floors={state.floors} pick={(item) => item.deathRate} tone={styles.death} />
                <FloorMetric title="클리어율" description="그 층에 들어간 모험 중 끝까지 클리어한 비율" floors={state.floors} pick={(item) => item.clearRate} tone={styles.clear} />
              </div>
              <TableView>
                <table><thead><tr><th>층</th><th>도달 모험</th><th>도달률</th><th>사망률</th><th>클리어율</th></tr></thead><tbody>{state.floors.map((item) => <tr key={item.floor}><th>{item.floor}층</th><td>{item.reachedRunCount}회</td><td>{percent(item.reachRate)}</td><td>{percent(item.deathRate)}</td><td>{percent(item.clearRate)}</td></tr>)}</tbody></table>
              </TableView>
            </>
          ) : <EmptyState text="집계할 층 데이터가 없습니다." />}
        </StatisticsSection>
      </main>
    </>
  );
}

const ITEM_PREVIEW = 8;
const ITEM_KINDS: ItemKind[] = ["artifact", "spell", "power"];

function ItemKindTabs({ items }: { items: ItemStatisticsDto[] }) {
  const [kind, setKind] = useState<ItemKind>("artifact");
  const label = ITEM_KIND_LABELS[kind];
  const kindItems = items.filter((item) => itemKind(item.itemId) === kind);
  return (
    <>
      <div className={styles.kindTabs}>
        <div className="seg" role="tablist" aria-label="아이템 종류">
          {ITEM_KINDS.map((key) => (
            <button
              key={key}
              type="button"
              role="tab"
              id={`item-tab-${key}`}
              aria-selected={kind === key}
              aria-controls="item-kind-panel"
              className={kind === key ? "on" : undefined}
              onClick={() => setKind(key)}
            >
              {ITEM_KIND_LABELS[key]}
            </button>
          ))}
        </div>
      </div>
      <div id="item-kind-panel" role="tabpanel" aria-labelledby={`item-tab-${kind}`}>
        {kindItems.length > 0
          ? <ItemList key={kind} items={kindItems} label={label} />
          : <EmptyState text={`집계할 ${label} 데이터가 없습니다.`} />}
      </div>
    </>
  );
}

function ItemList({ items, label }: { items: ItemStatisticsDto[]; label: string }) {
  const [showAll, setShowAll] = useState(false);
  const sorted = [...items].sort((a, b) => b.selectionRate - a.selectionRate);
  const visible = showAll ? sorted : sorted.slice(0, ITEM_PREVIEW);
  const scale = Math.max(1, ...sorted.map((item) => item.selectionRate));
  return (
    <>
      <div className={styles.artHead} aria-hidden="true"><span /><span>이름</span><span>선택률</span><span /><span>획득 후 클리어</span></div>
      <div role="img" aria-label={`${label} 선택률`}>
        {visible.map((item) => (
          // Rows key by itemId: item names are not unique (그건 내 잔상 is both an artifact and a spell).
          <div className={styles.artRow} key={item.itemId} title={`${item.itemName} · 선택률 ${percent(item.selectionRate)} · 획득 후 클리어 ${percent(item.clearRateAfterAcquisition)}`}>
            <ItemIcon itemId={item.itemId} size={36} />
            <span className={styles.artName}>{item.itemName}</span>
            <div className="bar-track"><div className="bar-fill" style={{ width: `${Math.min(100, (item.selectionRate / scale) * 100)}%` }} /></div>
            <span className={styles.val}>{percent(item.selectionRate)}</span>
            <span className={styles.cl}>{percent(item.clearRateAfterAcquisition)}</span>
          </div>
        ))}
      </div>
      {sorted.length > ITEM_PREVIEW && (
        <button type="button" className={styles.moreButton} onClick={() => setShowAll((value) => !value)}>
          {showAll ? "접기 ↑" : `전체 ${sorted.length}개 보기 ↓`}
        </button>
      )}
      <TableView>
        <table><thead><tr><th>{label}</th><th>선택 모험</th><th>선택률</th><th>획득 후 클리어율</th></tr></thead><tbody>{sorted.map((item) => <tr key={item.itemId}><th>{item.itemName}</th><td>{item.acquiredRunCount}회</td><td>{percent(item.selectionRate)}</td><td>{percent(item.clearRateAfterAcquisition)}</td></tr>)}</tbody></table>
      </TableView>
    </>
  );
}

function CharacterCard({ item }: { item: CharacterStatisticsDto }) {
  const portrait = characterPortrait(item.characterId);
  return (
    <div className={styles.ch}>
      {portrait ? <Image src={portrait} alt="" width={84} height={84} /> : <span className={styles.noPortrait} />}
      <h3>{item.characterName}</h3>
      <p>플레이 <b>{item.totalRuns.toLocaleString("ko-KR")}</b></p>
      <p>클리어율 <b>{percent(item.clearRate)}</b></p>
    </div>
  );
}

function FloorMetric({ title, description, floors, pick, tone }: {
  title: string;
  description: string;
  floors: FloorStatisticsDto[];
  pick: (item: FloorStatisticsDto) => number;
  tone?: string;
}) {
  return (
    <div className={`${styles.metric} ${tone ?? ""}`} role="img" aria-label={`층별 ${title}: ${floors.map((item) => `${item.floor}층 ${percent(pick(item))}`).join(", ")}`}>
      <h3>{title}</h3>
      <p>{description}</p>
      {floors.map((item) => (
        <div className="bar-row" key={item.floor} title={`${item.floor}층 ${percent(pick(item))}`}>
          <span>{item.floor}층</span>
          <div className="bar-track"><div className="bar-fill" style={{ width: `${Math.min(100, pick(item))}%` }} /></div>
          <span className="val">{percent(pick(item))}</span>
        </div>
      ))}
    </div>
  );
}

function TableView({ children }: { children: React.ReactNode }) {
  return <details className={styles.tableView}><summary>표로 보기</summary><div className={styles.tableWrap}>{children}</div></details>;
}

function Summary({ label, value, unit }: { label: string; value: string | number; unit?: string }) {
  return <div className="stat"><span>{label}</span><b>{value}</b>{unit && <small>{unit}</small>}</div>;
}

function StatisticsSection({ title, error, retry, children }: { title: string; error?: string; retry: () => Promise<void>; children: React.ReactNode }) {
  return <section className={`panel ${styles.section}`}><h2 className="section-title sm">{title}</h2>{error ? <SectionError message={error} retry={retry} /> : children}</section>;
}

function SectionError({ message, retry }: { message?: string; retry: () => Promise<void> }) {
  return <div className="inline-error" role="alert"><p>{message ?? "데이터를 불러오지 못했습니다."}</p><button onClick={() => void retry()}>다시 시도</button></div>;
}

function EmptyState({ text }: { text: string }) {
  return <div className="empty">{text}</div>;
}

function percent(value: number) { return `${value.toFixed(1)}%`; }
function formatTime(seconds: number) { const rounded = Math.round(seconds); return `${Math.floor(rounded / 60)}:${String(rounded % 60).padStart(2, "0")}`; }
