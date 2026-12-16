"use client";

import { FormEvent, useState } from "react";
import PageBanner from "@/components/page-banner";
import styles from "./feedback/admin-feedback.module.css";

// Token form shared by the admin pages. One login covers them all in the same tab (admin-token.ts).
export default function AdminLogin({ title, error, onSubmit }: {
  title: string;
  error: string | null;
  onSubmit: (token: string) => void;
}) {
  const [value, setValue] = useState("");

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = value.trim();
    if (trimmed) onSubmit(trimmed);
  };

  return (
    <>
      <PageBanner ribbon="개발자 전용" title={title} />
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
