"use client";

import Link from "next/link";
import { FormEvent, useCallback, useEffect, useState } from "react";
import NoticeBody from "@/components/notice-body";
import PageBanner from "@/components/page-banner";
import {
  adminCreateNotice,
  adminDeleteNotice,
  adminListNotices,
  adminUpdateNotice,
  ApiClientError,
  getErrorMessage,
  LATEST_NOTICE_REVALIDATE_SECONDS,
} from "@/lib/api-client";
import type { AdminNoticeDto, AdminNoticeListDto, NoticeWriteRequest } from "@/lib/meta-api-contract";
import { formatNoticeDate } from "@/lib/notice-date";
import AdminLogin from "../admin-login";
import { adminTokenStore, useAdminToken } from "../admin-token";
import shared from "../feedback/admin-feedback.module.css";
import styles from "./admin-notices.module.css";

const PAGE_SIZE = 20;
// Same limits as the backend (src/modules/notices/notices.types.ts).
const TITLE_MAX = 80;
const BODY_MAX = 10000;

type LoadResult = { key: string; list: AdminNoticeListDto | null; error: string | null };
// null: no form; "new": writing a new notice; otherwise the notice being edited.
type Editing = null | "new" | AdminNoticeDto;

export default function AdminNotices() {
  const token = useAdminToken();
  const [page, setPage] = useState(1);
  const [reloads, setReloads] = useState(0);
  const [result, setResult] = useState<LoadResult | null>(null);
  const [loginError, setLoginError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [editing, setEditing] = useState<Editing>(null);

  const requestKey = `${token}|${page}|${reloads}`;
  const loading = result?.key !== requestKey;
  const list = result?.list ?? null;
  const error = result?.key === requestKey ? result.error : null;
  const reload = () => setReloads((count) => count + 1);

  const logout = useCallback((text: string | null = null) => {
    setLoginError(text);
    setResult(null);
    setEditing(null);
    adminTokenStore.set(null);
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
    adminListNotices(token, page, PAGE_SIZE).then(
      (loaded) => { if (!cancelled) setResult({ key: requestKey, list: loaded, error: null }); },
      (caught: unknown) => {
        if (cancelled) return;
        const text = failure(caught);
        if (text) setResult((previous) => ({ key: requestKey, list: previous?.list ?? null, error: text }));
      },
    );
    return () => { cancelled = true; };
  }, [token, page, requestKey, failure]);

  if (token === undefined) return null;
  if (!token) {
    return (
      <AdminLogin
        title="공지 관리"
        error={loginError}
        onSubmit={(value) => {
          setLoginError(null);
          setMessage(null);
          adminTokenStore.set(value);
        }}
      />
    );
  }

  const handleError = (caught: unknown) => {
    const text = failure(caught);
    if (text) setMessage(text);
  };

  const published = (isHidden: boolean) =>
    isHidden ? "숨김으로 저장했어요. 사이트에는 나오지 않아요." : `저장했어요. 홈 화면에는 ${LATEST_NOTICE_REVALIDATE_SECONDS}초쯤 뒤에 반영돼요.`;

  return (
    <>
      <PageBanner
        ribbon="개발자 전용"
        title="공지 관리"
        description="여기서 쓴 공지는 공지사항 탭에 나오고, 가장 최근 공지는 홈 화면에도 보여요. 숨긴 공지는 이 화면에서만 보여요."
      />
      <main className="page">
        <section className="panel">
          <div className={shared.toolbar}>
            <button
              type="button"
              className="btn-primary btn-sm"
              disabled={editing !== null}
              onClick={() => { setMessage(null); setEditing("new"); }}
            >
              새 공지 쓰기
            </button>
            <div className={shared.tools}>
              {list && <span className={shared.count}>공지 {list.total.toLocaleString("ko-KR")}개</span>}
              <Link className="btn-ghost btn-sm" href="/notices" target="_blank">사이트에서 보기</Link>
              <Link className="btn-ghost btn-sm" href="/admin/feedback">피드백 관리</Link>
              <button type="button" className="btn-ghost btn-sm" onClick={reload} disabled={loading}>새로고침</button>
              <button type="button" className="btn-ghost btn-sm" onClick={() => logout()}>로그아웃</button>
            </div>
          </div>

          {message && <p className={shared.notice} role="status">{message}</p>}
          {error && (
            <div className="inline-error" role="alert">
              <p>{error}</p>
              <button type="button" onClick={reload}>다시 시도</button>
            </div>
          )}

          {editing === "new" && (
            <NoticeForm
              onCancel={() => setEditing(null)}
              onSubmit={async (body) => {
                await adminCreateNotice(token, body);
                setEditing(null);
                setMessage(published(body.isHidden));
                if (page !== 1) setPage(1);
                else reload();
              }}
              onError={handleError}
            />
          )}

          {list && list.notices.length > 0 ? (
            <ul className={shared.list} aria-busy={loading}>
              {list.notices.map((notice) =>
                editing !== null && editing !== "new" && editing.id === notice.id ? (
                  <li key={notice.id}>
                    <NoticeForm
                      initial={notice}
                      onCancel={() => setEditing(null)}
                      onSubmit={async (body) => {
                        await adminUpdateNotice(token, notice.id, body);
                        setEditing(null);
                        setMessage(published(body.isHidden));
                        reload();
                      }}
                      onError={handleError}
                    />
                  </li>
                ) : (
                  <NoticeCard
                    key={notice.id}
                    notice={notice}
                    editingOther={editing !== null}
                    onEdit={() => { setMessage(null); setEditing(notice); }}
                    onHide={async (isHidden) => {
                      await adminUpdateNotice(token, notice.id, { isHidden });
                      setMessage(isHidden ? "공지를 숨겼어요." : published(false));
                      reload();
                    }}
                    onDelete={async () => {
                      await adminDeleteNotice(token, notice.id);
                      setMessage("공지를 삭제했어요.");
                      // Deleting the last notice on a page moves back one page.
                      if (list.notices.length === 1 && page > 1) setPage(page - 1);
                      else reload();
                    }}
                    onError={handleError}
                  />
                ),
              )}
            </ul>
          ) : (
            list && !loading && editing !== "new" && <div className="empty">아직 공지가 없어요.</div>
          )}

          {list && list.totalPages > 1 && (
            <nav className={shared.pager} aria-label="페이지">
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

function NoticeForm({ initial, onSubmit, onCancel, onError }: {
  initial?: AdminNoticeDto;
  onSubmit: (body: NoticeWriteRequest) => Promise<void>;
  onCancel: () => void;
  onError: (error: unknown) => void;
}) {
  const [title, setTitle] = useState(initial?.title ?? "");
  const [body, setBody] = useState(initial?.body ?? "");
  const [isHidden, setIsHidden] = useState(initial?.isHidden ?? false);
  const [preview, setPreview] = useState(false);
  const [pending, setPending] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmedTitle = title.trim();
    const trimmedBody = body.trim();
    if (trimmedTitle.length < 2) return setFormError("제목은 2자 이상 써 주세요.");
    if (!trimmedBody) return setFormError("내용을 써 주세요.");
    setFormError(null);
    setPending(true);
    try {
      await onSubmit({ title: trimmedTitle, body: trimmedBody, isHidden });
    } catch (caught) {
      onError(caught);
    } finally {
      setPending(false);
    }
  };

  return (
    <form className={styles.form} onSubmit={(event) => void submit(event)}>
      <h2 className={styles.formTitle}>{initial ? "공지 고치기" : "새 공지"}</h2>
      <label className="field">
        <span>제목</span>
        <input value={title} maxLength={TITLE_MAX} onChange={(event) => setTitle(event.target.value)} autoFocus />
        <small>{title.length} / {TITLE_MAX}</small>
      </label>
      <div className="field">
        <span className={styles.bodyHead}>
          내용
          <span className={styles.tabs}>
            <button type="button" className={!preview ? styles.on : undefined} onClick={() => setPreview(false)}>쓰기</button>
            <button type="button" className={preview ? styles.on : undefined} onClick={() => setPreview(true)}>미리보기</button>
          </span>
        </span>
        {preview ? (
          <NoticeBody className={styles.preview} text={body.trim() || "내용이 비어 있어요."} />
        ) : (
          <textarea value={body} maxLength={BODY_MAX} rows={12} onChange={(event) => setBody(event.target.value)} aria-label="내용" />
        )}
        <small>줄바꿈은 그대로 보이고, http로 시작하는 주소는 링크가 돼요. {body.length.toLocaleString("ko-KR")} / {BODY_MAX.toLocaleString("ko-KR")}</small>
      </div>
      <label className={styles.check}>
        <input type="checkbox" checked={isHidden} onChange={(event) => setIsHidden(event.target.checked)} />
        숨김으로 저장(사이트에 올리지 않고 초안으로 둔다)
      </label>
      {formError && <p className={shared.error} role="alert">{formError}</p>}
      <div className={shared.actions}>
        <button type="button" className="btn-ghost btn-sm" disabled={pending} onClick={onCancel}>취소</button>
        <button type="submit" className="btn-primary btn-sm" disabled={pending}>
          {isHidden ? "숨김으로 저장" : initial?.isHidden === false ? "고친 내용 저장" : "올리기"}
        </button>
      </div>
    </form>
  );
}

function NoticeCard({ notice, editingOther, onEdit, onHide, onDelete, onError }: {
  notice: AdminNoticeDto;
  editingOther: boolean;
  onEdit: () => void;
  onHide: (isHidden: boolean) => Promise<void>;
  onDelete: () => Promise<void>;
  onError: (error: unknown) => void;
}) {
  const [confirming, setConfirming] = useState(false);
  const [pending, setPending] = useState(false);
  const edited = notice.updatedAt.slice(0, 16) !== notice.createdAt.slice(0, 16);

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
    <li className={`${shared.card} ${notice.isHidden ? shared.hidden : ""}`}>
      <div className={shared.head}>
        {notice.isHidden && <span className={`tag ${shared.hiddenTag}`}>숨김</span>}
        <h2 className={shared.title}>{notice.title}</h2>
      </div>
      <div className={shared.meta}>
        <time dateTime={notice.createdAt}>{formatNoticeDate(notice.createdAt)}</time>
        {edited && <span>고침 {formatNoticeDate(notice.updatedAt)}</span>}
        {!notice.isHidden && <Link href={`/notices/${notice.id}`} target="_blank">사이트에서 보기</Link>}
        <code className={shared.id}>{notice.id}</code>
      </div>
      <NoticeBody className={shared.body} text={notice.body} />
      <div className={shared.actions}>
        {confirming ? (
          <>
            <span className={shared.confirmText}>정말 삭제할까요? 되돌릴 수 없어요.</span>
            <button type="button" className={`btn-sm ${shared.danger}`} disabled={pending} onClick={() => void run(onDelete)}>삭제</button>
            <button type="button" className="btn-ghost btn-sm" disabled={pending} onClick={() => setConfirming(false)}>아니요</button>
          </>
        ) : (
          <>
            <button type="button" className="btn-ghost btn-sm" disabled={pending || editingOther} onClick={onEdit}>고치기</button>
            <button type="button" className="btn-ghost btn-sm" disabled={pending} onClick={() => void run(() => onHide(!notice.isHidden))}>
              {notice.isHidden ? "올리기" : "숨기기"}
            </button>
            <button type="button" className={`btn-ghost btn-sm ${shared.del}`} disabled={pending} onClick={() => setConfirming(true)}>삭제</button>
          </>
        )}
      </div>
    </li>
  );
}
