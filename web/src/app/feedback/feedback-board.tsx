"use client";

import Link from "next/link";
import { clearFeedbackLists, publicRead, usePublicRead } from "@/lib/public-read";
import WalkingLoader from "@/components/walking-loader";
import { FormEvent, useCallback, useEffect, useRef, useState } from "react";
import PageBanner from "@/components/page-banner";
import { ApiClientError, createFeedback, deleteFeedback, getErrorMessage, getFeedbackList, getFeedbackPost, unlockFeedback } from "@/lib/api-client";
import type { FeedbackKind, FeedbackPostDto, FeedbackSummaryDto } from "@/lib/meta-api-contract";
import { KNOWN_ISSUES, SITE } from "@/lib/site-config";
import { KIND_SLUGS } from "./kinds";
import styles from "./feedback.module.css";

const KIND_LABEL: Record<FeedbackKind, string> = { BUG: "버그", BALANCE: "밸런스", OPINION: "의견" };
const KINDS: FeedbackKind[] = ["BUG", "BALANCE", "OPINION"];

type Modal =
  | { type: "write" }
  | { type: "unlock"; post: FeedbackSummaryDto; purpose: "open" | "delete" }
  | { type: "view"; post: FeedbackPostDto; password?: string }
  | null;

export default function FeedbackBoard({ kind, page, prefill }: {
  kind: FeedbackKind | null;
  page: number;
  prefill: { nickname?: string; gameVersion?: string };
}) {
  const fetchList = useCallback((signal: AbortSignal, onRetry: (message: string) => void) =>
    publicRead(`feedback:${kind}:${page}`, () => getFeedbackList(kind, page, 15), signal, onRetry),
  [kind, page]);
  const { data: list, error, loading, message, reload } = usePublicRead(fetchList);
  const [modal, setModal] = useState<Modal>(null);
  const [loadingId, setLoadingId] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const href = (nextKind: FeedbackKind | null, page = 1) => {
    const params = new URLSearchParams();
    if (nextKind) params.set("kind", KIND_SLUGS[nextKind]);
    if (page > 1) params.set("page", String(page));
    const query = params.toString();
    return query ? `/feedback?${query}` : "/feedback";
  };

  const open = async (post: FeedbackSummaryDto) => {
    setNotice(null);
    if (post.isPrivate) {
      setModal({ type: "unlock", post, purpose: "open" });
      return;
    }
    setLoadingId(post.id);
    try {
      setModal({ type: "view", post: await getFeedbackPost(post.id) });
    } catch (openError) {
      setNotice(getErrorMessage(openError));
    } finally {
      setLoadingId(null);
    }
  };

  const done = (message: string) => {
    setModal(null);
    setNotice(message);
    clearFeedbackLists();
    void reload();
  };

  return (
    <>
      <PageBanner ribbon="공개 베타 피드백" title="피드백 게시판" description="버그 제보, 밸런스 의견, 하고 싶은 말 무엇이든 남겨 주세요. 로그인은 필요 없어요.">
        <button type="button" className={`btn-primary ${styles.write}`} onClick={() => { setNotice(null); setModal({ type: "write" }); }}>
          <PenIcon />글쓰기
        </button>
      </PageBanner>
      <main className="page">
        <div className={styles.layout}>
          <section aria-labelledby="board-title">
            <h2 id="board-title" className="visually-hidden">피드백 목록</h2>
            <div className={styles.toolbar}>
              <nav className="seg" aria-label="종류">
                <Link href={href(null)} className={kind === null ? "on" : undefined} aria-current={kind === null ? "page" : undefined}>전체</Link>
                {KINDS.map((item) => (
                  <Link key={item} href={href(item)} className={kind === item ? "on" : undefined} aria-current={kind === item ? "page" : undefined}>
                    {KIND_LABEL[item]}
                  </Link>
                ))}
              </nav>
              {list && <span className={styles.count}>글 {list.total.toLocaleString("ko-KR")}개</span>}
            </div>
            {notice && <p className={styles.notice} role="status">{notice}</p>}
            {loading ? (
              <div className="panel empty">
                <WalkingLoader message="글을 불러오는 중입니다…" />
                {message && <p role="status">{message}</p>}
              </div>
            ) : error ? (
              <div className="inline-error" role="alert">
                <p>{error}</p>
                <button onClick={reload}>다시 시도</button>
              </div>
            ) : list && list.posts.length > 0 ? (
              <>
                <ul className={`panel ${styles.board}`}>
                  {list.posts.map((post) => (
                    <li key={post.id}>
                      <button
                        type="button"
                        className={`${styles.post} ${post.isPrivate ? styles.private : ""}`}
                        onClick={() => void open(post)}
                        aria-busy={loadingId === post.id}
                      >
                        <span className={`tag ${KIND_SLUGS[post.kind]}`}>{KIND_LABEL[post.kind]}</span>
                        <span className={styles.title}>
                          {post.isPrivate ? <><LockIcon size={15} className={styles.lock} />비공개 글입니다</> : post.title}
                        </span>
                        <span className={styles.who}>{post.nickname || "익명"}</span>
                        <span className={styles.ver}>{post.gameVersion ?? ""}</span>
                        <time className={styles.date} dateTime={post.createdAt}>{formatShortDate(post.createdAt)}</time>
                      </button>
                    </li>
                  ))}
                </ul>
                {list.totalPages > 1 && <Pager kind={kind} page={list.page} totalPages={list.totalPages} href={href} />}
              </>
            ) : (
              <div className="panel empty">
                {kind ? `${KIND_LABEL[kind]} 글이 아직 없어요.` : "아직 글이 없어요. 첫 피드백을 남겨 주세요!"}
              </div>
            )}
          </section>

          <aside className={styles.side}>
            {KNOWN_ISSUES.length > 0 && (
              <section className="panel">
                <h2 className="section-title sm">알려진 문제</h2>
                {KNOWN_ISSUES.map((issue) => (
                  <div className={styles.issue} key={issue.text}>
                    <span className={`${styles.st} ${styles[issue.status]}`}>{issue.status === "fixing" ? "고치는 중" : "확인함"}</span>
                    <span>{issue.text}</span>
                  </div>
                ))}
              </section>
            )}
            <section className={`panel ${styles.help}`}>
              <h2 className="section-title sm">제보 팁</h2>
              <ul>
                <li>버그는 <b>어느 층·어떤 방</b>에서 무엇을 하다가 생겼는지 적어 주세요.</li>
                <li>같은 일이 <b>다시 일어나는지</b> 알려 주시면 고치기 쉬워요.</li>
                <li>개인적인 내용이 있다면 <b>비공개</b>로 올려 주세요. 운영자만 볼 수 있어요.</li>
              </ul>
            </section>
          </aside>
        </div>
      </main>

      {modal?.type === "write" && (
        <WriteModal prefill={prefill} onClose={() => setModal(null)} onDone={() => done("글을 등록했어요.")} />
      )}
      {modal?.type === "unlock" && (
        <UnlockModal
          purpose={modal.purpose}
          onClose={() => setModal(null)}
          onSubmit={async (password) => {
            if (modal.purpose === "delete") {
              await deleteFeedback(modal.post.id, password);
              done("글을 삭제했어요.");
            } else {
              setModal({ type: "view", post: await unlockFeedback(modal.post.id, password), password });
            }
          }}
        />
      )}
      {modal?.type === "view" && (
        <ViewModal
          post={modal.post}
          onClose={() => setModal(null)}
          onDelete={async () => {
            if (modal.password) {
              await deleteFeedback(modal.post.id, modal.password);
              done("글을 삭제했어요.");
            } else {
              setModal({ type: "unlock", post: { ...modal.post, title: modal.post.title }, purpose: "delete" });
            }
          }}
        />
      )}
    </>
  );
}

function Pager({ kind, page, totalPages, href }: {
  kind: FeedbackKind | null;
  page: number;
  totalPages: number;
  href: (kind: FeedbackKind | null, page?: number) => string;
}) {
  // A window of up to 5 page numbers around the current one.
  const start = Math.max(1, Math.min(page - 2, totalPages - 4));
  const pages = Array.from({ length: Math.min(5, totalPages) }, (_, index) => start + index);
  return (
    <nav className={styles.pager} aria-label="페이지">
      {page > 1 && <Link href={href(kind, page - 1)}>← 이전</Link>}
      {pages.map((number) => (
        <Link key={number} href={href(kind, number)} className={number === page ? styles.on : undefined} aria-current={number === page ? "page" : undefined}>
          {number}
        </Link>
      ))}
      {page < totalPages && <Link href={href(kind, page + 1)}>다음 →</Link>}
    </nav>
  );
}

function WriteModal({ prefill, onClose, onDone }: {
  prefill: { nickname?: string; gameVersion?: string };
  onClose: () => void;
  onDone: () => void;
}) {
  const [kind, setKind] = useState<FeedbackKind>("BUG");
  const [isPrivate, setIsPrivate] = useState(false);
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [nickname, setNickname] = useState(prefill.nickname ?? "");
  const [gameVersion, setGameVersion] = useState(prefill.gameVersion ?? SITE.versionLabel);
  const [password, setPassword] = useState("");
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmedTitle = title.trim();
    const trimmedBody = body.trim();
    if (trimmedTitle.length < 2) return setError("제목을 2자 이상 적어 주세요.");
    if (trimmedBody.length < 5) return setError("내용을 5자 이상 적어 주세요.");
    if (password.length < 4) return setError("비밀번호를 4자 이상 정해 주세요.");
    setPending(true);
    setError(null);
    try {
      await createFeedback({
        kind,
        title: trimmedTitle,
        body: trimmedBody,
        isPrivate,
        password,
        nickname: nickname.trim() || undefined,
        gameVersion: gameVersion.trim() || undefined,
      });
      onDone();
    } catch (submitError) {
      setError(getErrorMessage(submitError));
      setPending(false);
    }
  };

  return (
    <ModalFrame labelledBy="write-title" onClose={onClose}>
      <form onSubmit={(event) => void submit(event)} noValidate>
        <h2 id="write-title">피드백 남기기</h2>
        <div className="field" role="group" aria-labelledby="kind-label">
          <span id="kind-label">종류</span>
          <div className="seg">
            {KINDS.map((item) => (
              <button key={item} type="button" className={kind === item ? "on" : undefined} aria-pressed={kind === item} onClick={() => setKind(item)}>
                <KindIcon kind={item} />{KIND_LABEL[item]}
              </button>
            ))}
          </div>
        </div>
        <label className="field"><span>제목</span>
          <input value={title} onChange={(event) => setTitle(event.target.value)} maxLength={60} placeholder="한 줄로 요약해 주세요" autoFocus />
        </label>
        <label className="field"><span>내용</span>
          <textarea value={body} onChange={(event) => setBody(event.target.value)} maxLength={3000} placeholder="어떤 상황이었는지 자유롭게 적어 주세요." />
          <small>{body.length.toLocaleString("ko-KR")} / 3,000자</small>
        </label>
        <div className="row-2">
          <label className="field"><span>닉네임 <small>(선택)</small></span>
            <input value={nickname} onChange={(event) => setNickname(event.target.value)} maxLength={20} placeholder="게임 닉네임 또는 비워 두기" autoComplete="nickname" />
          </label>
          <label className="field"><span>게임 버전</span>
            <input value={gameVersion} onChange={(event) => setGameVersion(event.target.value)} maxLength={32} />
          </label>
        </div>
        <div className="row-2">
          <div className="field" role="group" aria-labelledby="vis-label">
            <span id="vis-label">공개 여부</span>
            <div className="seg">
              <button type="button" className={!isPrivate ? "on" : undefined} aria-pressed={!isPrivate} onClick={() => setIsPrivate(false)}>공개</button>
              <button type="button" className={isPrivate ? "on" : undefined} aria-pressed={isPrivate} onClick={() => setIsPrivate(true)}>
                <LockIcon size={17} className="ico" />비공개
              </button>
            </div>
            <p className={styles.visHelp}>
              {isPrivate ? "목록에는 ‘비공개 글입니다’로만 보이고, 나와 운영자만 열 수 있어요." : "누구나 목록에서 제목과 내용을 볼 수 있어요."}
            </p>
          </div>
          <label className="field"><span>비밀번호</span>
            <input type="password" value={password} onChange={(event) => setPassword(event.target.value)} maxLength={64} placeholder="4자 이상" autoComplete="new-password" />
            <small>글을 지우거나 비공개 글을 열 때 써요.</small>
          </label>
        </div>
        {error && <p className={styles.formError} role="alert">{error}</p>}
        <div className="modal-actions">
          <button type="button" className="btn-ghost btn-sm" onClick={onClose}>취소</button>
          <button type="submit" className="btn-primary btn-sm" disabled={pending}>{pending ? "등록 중…" : "등록하기"}</button>
        </div>
      </form>
    </ModalFrame>
  );
}

function UnlockModal({ purpose, onClose, onSubmit }: {
  purpose: "open" | "delete";
  onClose: () => void;
  onSubmit: (password: string) => Promise<void>;
}) {
  const [password, setPassword] = useState("");
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!password) return setError("비밀번호를 입력해 주세요.");
    setPending(true);
    setError(null);
    try {
      await onSubmit(password);
    } catch (submitError) {
      setError(submitError instanceof ApiClientError && submitError.code === "FEEDBACK_NOT_FOUND"
        ? "이미 지워진 글이에요."
        : getErrorMessage(submitError));
      setPending(false);
    }
  };

  return (
    <ModalFrame labelledBy="unlock-title" onClose={onClose} narrow>
      <form className={styles.lockBox} onSubmit={(event) => void submit(event)}>
        <LockIcon size={46} className={styles.lockBig} />
        <h2 id="unlock-title">{purpose === "delete" ? "글을 지울까요?" : "비공개 글이에요"}</h2>
        <p>{purpose === "delete" ? "글을 쓸 때 정한 비밀번호를 넣으면 지워져요. 되돌릴 수 없어요." : "글을 쓸 때 정한 비밀번호를 넣으면 볼 수 있어요."}</p>
        <label className="field">
          <input type="password" value={password} onChange={(event) => setPassword(event.target.value)} placeholder="비밀번호" aria-label="비밀번호" autoComplete="current-password" autoFocus />
        </label>
        {error && <p className={styles.formError} role="alert">{error}</p>}
        <div className={`modal-actions ${styles.center}`}>
          <button type="button" className="btn-ghost btn-sm" onClick={onClose}>취소</button>
          <button type="submit" className="btn-primary btn-sm" disabled={pending}>{purpose === "delete" ? "삭제하기" : "열기"}</button>
        </div>
      </form>
    </ModalFrame>
  );
}

function ViewModal({ post, onClose, onDelete }: { post: FeedbackPostDto; onClose: () => void; onDelete: () => Promise<void> }) {
  const [error, setError] = useState<string | null>(null);
  const [confirming, setConfirming] = useState(false);

  const remove = async () => {
    setError(null);
    try {
      await onDelete();
    } catch (deleteError) {
      setError(getErrorMessage(deleteError));
    }
  };

  return (
    <ModalFrame labelledBy="view-title" onClose={onClose}>
      <article className={styles.view}>
        <h2 id="view-title">{post.isPrivate && <LockIcon size={18} className={styles.lock} />}{post.title}</h2>
        <div className={styles.meta}>
          <span className={`tag ${KIND_SLUGS[post.kind]}`}>{KIND_LABEL[post.kind]}</span>
          <span className={styles.author}>{post.nickname || "익명"}</span>
          {post.gameVersion && <><span aria-hidden="true">·</span><span>{post.gameVersion}</span></>}
          <span aria-hidden="true">·</span>
          <time dateTime={post.createdAt}>{formatDate(post.createdAt)}</time>
        </div>
        <div className={styles.body}>{post.body}</div>
        {error && <p className={styles.formError} role="alert">{error}</p>}
        {confirming ? (
          <div className={styles.confirm} role="group" aria-labelledby="confirm-title">
            <h3 id="confirm-title">정말 지울까요?</h3>
            <div className={styles.confirmButtons}>
              <button type="button" className={`btn-sm ${styles.danger}`} onClick={() => void remove()}>삭제</button>
              <button type="button" className="btn-ghost btn-sm" onClick={() => setConfirming(false)}>아니요</button>
            </div>
          </div>
        ) : (
          <div className="modal-actions">
            <button type="button" className={`btn-ghost btn-sm ${styles.del}`} onClick={() => setConfirming(true)}>삭제</button>
            <button type="button" className="btn-ghost btn-sm" onClick={onClose}>닫기</button>
          </div>
        )}
      </article>
    </ModalFrame>
  );
}

// Overlay + dialog. Escape and a click on the backdrop close it; focus returns to where it was.
function ModalFrame({ labelledBy, onClose, narrow, children }: {
  labelledBy: string;
  onClose: () => void;
  narrow?: boolean;
  children: React.ReactNode;
}) {
  const dialog = useRef<HTMLDivElement>(null);
  // Keep the latest callback without re-running the mount effect (which moves focus) on every parent render.
  const close = useRef(onClose);
  useEffect(() => { close.current = onClose; });
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    if (!dialog.current?.contains(document.activeElement)) dialog.current?.focus();
    const onKey = (event: KeyboardEvent) => { if (event.key === "Escape") close.current(); };
    document.addEventListener("keydown", onKey);
    const overflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = overflow;
      previous?.focus();
    };
  }, []);

  return (
    <div className="modal-back open" onMouseDown={(event) => { if (event.target === event.currentTarget) onClose(); }}>
      <div ref={dialog} className={`modal ${narrow ? styles.narrow : ""}`} role="dialog" aria-modal="true" aria-labelledby={labelledBy} tabIndex={-1}>
        {children}
      </div>
    </div>
  );
}

function formatShortDate(value: string) {
  const date = new Date(value);
  return `${String(date.getMonth() + 1).padStart(2, "0")}.${String(date.getDate()).padStart(2, "0")}`;
}
function formatDate(value: string) {
  return new Date(value).toLocaleString("ko-KR", { dateStyle: "medium", timeStyle: "short" });
}

function PenIcon() {
  return <svg className="ico" width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M4 20h4L19 9l-4-4L4 16z" /><path d="m13.5 6.5 4 4" /></svg>;
}
function LockIcon({ size, className }: { size: number; className?: string }) {
  return <svg className={className} width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" aria-hidden="true"><rect x="5" y="11" width="14" height="10" rx="2" /><path d="M8 11V8a4 4 0 0 1 8 0v3" /></svg>;
}
function KindIcon({ kind }: { kind: FeedbackKind }) {
  const paths = {
    BUG: <><rect x="7" y="8" width="10" height="12" rx="5" /><path d="M9 8a3 3 0 0 1 6 0M12 12v8M3 13h4M17 13h4M4 8l3 2M20 8l-3 2M4 19l3-2M20 19l-3-2" /></>,
    BALANCE: <><path d="M12 4v16M7 20h10M5 7h14" /><path d="m5 7-3 6a3 3 0 0 0 6 0zM19 7l-3 6a3 3 0 0 0 6 0z" /></>,
    OPINION: <path d="M20 12a8 7 0 0 1-11.5 6.3L4 20l1.4-3.6A7 7 0 0 1 4 12a8 7 0 0 1 16 0z" />,
  }[kind];
  return <svg className="ico" width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths}</svg>;
}
