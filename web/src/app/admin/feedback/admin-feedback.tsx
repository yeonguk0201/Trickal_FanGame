"use client";

import { FormEvent, useCallback, useEffect, useState, useSyncExternalStore } from "react";
import PageBanner from "@/components/page-banner";
import {
  adminDeleteFeedback,
  adminListFeedback,
  adminSetFeedbackHidden,
  ApiClientError,
  getErrorMessage,
} from "@/lib/api-client";
import type { AdminFeedbackListDto, AdminFeedbackPostDto, FeedbackKind } from "@/lib/meta-api-contract";
import styles from "./admin-feedback.module.css";

// sessionStorage: the token is gone when the tab closes. Post text is rendered as React text only, never as HTML.
const TOKEN_KEY = "feedbackAdminToken";
const PAGE_SIZE = 20;
const KINDS: FeedbackKind[] = ["BUG", "BALANCE", "OPINION"];
const KIND_LABEL: Record<FeedbackKind, string> = { BUG: "버그", BALANCE: "밸런스", OPINION: "의견" };
const KIND_CLASS: Record<FeedbackKind, string> = { BUG: "bug", BALANCE: "balance", OPINION: "opinion" };

// The token lives in sessionStorage; components read it through this store (undefined while rendering on the server).
const tokenListeners = new Set<() => void>();
const tokenStore = {
  subscribe(listener: () => void) {
    tokenListeners.add(listener);
    return () => { tokenListeners.delete(listener); };
  },
  get: () => sessionStorage.getItem(TOKEN_KEY),
  set(value: string | null) {
    if (value) sessionStorage.setItem(TOKEN_KEY, value);
    else sessionStorage.removeItem(TOKEN_KEY);
    tokenListeners.forEach((listener) => listener());
  },
};

type LoadResult = { key: string; list: AdminFeedbackListDto | null; error: string | null };

export default function AdminFeedback() {
  const token = useSyncExternalStore(tokenStore.subscribe, tokenStore.get, () => undefined);
  const [kind, setKind] = useState<FeedbackKind | null>(null);
  const [page, setPage] = useState(1);
  const [reloads, setReloads] = useState(0);
  const [result, setResult] = useState<LoadResult | null>(null);
  const [loginError, setLoginError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const requestKey = `${token}|${kind}|${page}|${reloads}`;
  const loading = result?.key !== requestKey;
  const list = result?.list ?? null;
  const error = result?.key === requestKey ? result.error : null;
  const reload = () => setReloads((count) => count + 1);

  const logout = useCallback((message: string | null = null) => {
    setLoginError(message);
    setResult(null);
    tokenStore.set(null);
  }, []);

  // A 401 means the token is wrong or was rotated: drop it and ask again.
  const failure = useCallback((caught: unknown): string | null => {
    if (caught instanceof ApiClientError && caught.status === 401) {
      logout("토큰이 맞지 않아요. 다시 입력해 주세요.");
      return null;
    }
    return getErrorMessage(caught);
  }, [logout]);

  useEffect(() => {
    if (!token) return;
    let cancelled = false;
    adminListFeedback(token, kind, page, PAGE_SIZE).then(
      (loaded) => { if (!cancelled) setResult({ key: requestKey, list: loaded, error: null }); },
      (caught: unknown) => {
        if (cancelled) return;
        const message = failure(caught);
        if (message) setResult((previous) => ({ key: requestKey, list: previous?.list ?? null, error: message }));
      },
    );
    return () => { cancelled = true; };
  }, [token, kind, page, requestKey, failure]);

  if (token === undefined) return null;
  if (!token) {
    return (
      <Login
        error={loginError}
        onSubmit={(value) => {
          setLoginError(null);
          setNotice(null);
          tokenStore.set(value);
        }}
      />
    );
  }

  const handleError = (caught: unknown) => {
    const message = failure(caught);
    if (message) setNotice(message);
  };

  const changeKind = (next: FeedbackKind | null) => { setKind(next); setPage(1); setNotice(null); };

  return (
    <>
      <PageBanner ribbon="개발자 전용" title="피드백 관리" description="비공개·숨긴 글까지 모두 보여요. 숨긴 글은 게시판에 나오지 않고, 삭제는 되돌릴 수 없어요." />
      <main className="page">
        <section className="panel">
          <div className={styles.toolbar}>
            <div className="seg" role="group" aria-label="종류">
              <button type="button" className={kind === null ? "on" : undefined} aria-pressed={kind === null} onClick={() => changeKind(null)}>전체</button>
              {KINDS.map((item) => (
                <button key={item} type="button" className={kind === item ? "on" : undefined} aria-pressed={kind === item} onClick={() => changeKind(item)}>
                  {KIND_LABEL[item]}
                </button>
              ))}
            </div>
            <div className={styles.tools}>
              {list && <span className={styles.count}>글 {list.total.toLocaleString("ko-KR")}개</span>}
              <button type="button" className="btn-ghost btn-sm" onClick={reload} disabled={loading}>새로고침</button>
              <button type="button" className="btn-ghost btn-sm" onClick={() => logout()}>로그아웃</button>
            </div>
          </div>

          {notice && <p className={styles.notice} role="status">{notice}</p>}
          {error && (
            <div className="inline-error" role="alert">
              <p>{error}</p>
              <button type="button" onClick={reload}>다시 시도</button>
            </div>
          )}

          {list && list.posts.length > 0 ? (
            <ul className={styles.list} aria-busy={loading}>
              {list.posts.map((post) => (
                <PostCard
                  key={post.id}
                  post={post}
                  onHide={async (isHidden) => {
                    await adminSetFeedbackHidden(token, post.id, isHidden);
                    setNotice(isHidden ? "글을 숨겼어요." : "글을 다시 보이게 했어요.");
                    reload();
                  }}
                  onDelete={async () => {
                    await adminDeleteFeedback(token, post.id);
                    setNotice("글을 삭제했어요.");
                    // Deleting the last post on a page moves back one page.
                    if (list.posts.length === 1 && page > 1) setPage(page - 1);
                    else reload();
                  }}
                  onError={handleError}
                />
              ))}
            </ul>
          ) : (
            list && !loading && <div className="empty">글이 없어요.</div>
          )}

          {list && list.totalPages > 1 && (
            <nav className={styles.pager} aria-label="페이지">
              <button type="button" className="btn-ghost btn-sm" disabled={page <= 1 || loading} onClick={() => setPage(page - 1)}>← 이전</button>
              <span>{page} / {list.totalPages}</span>
              <button type="button" className="btn-ghost btn-sm" disabled={page >= list.totalPages || loading} onClick={() => setPage(page + 1)}>다음 →</button>
            </nav>
          )}
        </section>
      </main>
    </>
  );
}

function Login({ error, onSubmit }: { error: string | null; onSubmit: (token: string) => void }) {
  const [value, setValue] = useState("");

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = value.trim();
    if (trimmed) onSubmit(trimmed);
  };

  return (
    <>
      <PageBanner ribbon="개발자 전용" title="피드백 관리" />
      <main className="page">
        <form className={`panel ${styles.login}`} onSubmit={submit}>
          <label className="field">
            <span>관리자 토큰</span>
            <input
              type="password"
              value={value}
              onChange={(event) => setValue(event.target.value)}
              autoComplete="current-password"
              autoFocus
            />
            <small>API 서버의 FEEDBACK_ADMIN_TOKEN 값이에요. 이 탭을 닫으면 지워져요.</small>
          </label>
          {error && <p className={styles.error} role="alert">{error}</p>}
          <button type="submit" className="btn-primary btn-sm">들어가기</button>
        </form>
      </main>
    </>
  );
}

function PostCard({ post, onHide, onDelete, onError }: {
  post: AdminFeedbackPostDto;
  onHide: (isHidden: boolean) => Promise<void>;
  onDelete: () => Promise<void>;
  onError: (error: unknown) => void;
}) {
  const [confirming, setConfirming] = useState(false);
  const [pending, setPending] = useState(false);

  const run = async (action: () => Promise<void>) => {
    setPending(true);
    try {
      await action();
    } catch (caught) {
      onError(caught);
    } finally {
      setPending(false);
    }
  };

  return (
    <li className={`${styles.card} ${post.isHidden ? styles.hidden : ""}`}>
      <div className={styles.head}>
        <span className={`tag ${KIND_CLASS[post.kind]}`}>{KIND_LABEL[post.kind]}</span>
        {post.isPrivate && <span className="tag outline">비공개</span>}
        {post.isHidden && <span className={`tag ${styles.hiddenTag}`}>숨김</span>}
        <h2 className={styles.title}>{post.title}</h2>
      </div>
      <div className={styles.meta}>
        <span className={styles.author}>{post.nickname || "익명"}</span>
        {post.gameVersion && <span>{post.gameVersion}</span>}
        <time dateTime={post.createdAt}>{new Date(post.createdAt).toLocaleString("ko-KR", { dateStyle: "medium", timeStyle: "short" })}</time>
        <code className={styles.id}>{post.id}</code>
      </div>
      <div className={styles.body}>{post.body}</div>
      <div className={styles.actions}>
        {confirming ? (
          <>
            <span className={styles.confirmText}>정말 삭제할까요? 되돌릴 수 없어요.</span>
            <button type="button" className={`btn-sm ${styles.danger}`} disabled={pending} onClick={() => void run(onDelete)}>삭제</button>
            <button type="button" className="btn-ghost btn-sm" disabled={pending} onClick={() => setConfirming(false)}>아니요</button>
          </>
        ) : (
          <>
            <button type="button" className="btn-ghost btn-sm" disabled={pending} onClick={() => void run(() => onHide(!post.isHidden))}>
              {post.isHidden ? "다시 보이기" : "숨기기"}
            </button>
            <button type="button" className={`btn-ghost btn-sm ${styles.del}`} disabled={pending} onClick={() => setConfirming(true)}>삭제</button>
          </>
        )}
      </div>
    </li>
  );
}
