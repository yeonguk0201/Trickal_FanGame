"use client";

import Image from "next/image";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { FormEvent, useEffect, useRef, useState } from "react";

const TABS = [
  { href: "/", label: "홈", match: (path: string) => path === "/" },
  {
    href: "/search",
    label: "전적",
    match: (path: string) => ["/search", "/users", "/runs"].some((prefix) => path.startsWith(prefix)),
  },
  { href: "/rankings", label: "랭킹", match: (path: string) => path.startsWith("/rankings") },
  { href: "/statistics", label: "통계", match: (path: string) => path.startsWith("/statistics") },
  { href: "/feedback", label: "피드백", match: (path: string) => path.startsWith("/feedback") },
  { href: "/notices", label: "공지사항", match: (path: string) => path.startsWith("/notices") },
];

export default function SiteHeader() {
  const pathname = usePathname();
  const router = useRouter();
  const header = useRef<HTMLElement>(null);
  const [menuOpen, setMenuOpen] = useState(false);
  const [query, setQuery] = useState("");

  // Close the mobile menu after a navigation. Adjusting state during render on a changed key is the
  // React-recommended alternative to an effect here.
  const [lastPath, setLastPath] = useState(pathname);
  if (lastPath !== pathname) {
    setLastPath(pathname);
    setMenuOpen(false);
  }

  // Transparent over the page's [data-fade] hero/banner, fully tinted (--p = 1) once the header's bottom
  // reaches the banner's bottom, where the cream background starts. Pages without a banner get a solid header.
  useEffect(() => {
    let frame = 0;
    const update = () => {
      frame = 0;
      const el = header.current;
      if (!el) return;
      const fade = document.querySelector<HTMLElement>("[data-fade]");
      let p = 1;
      if (fade) {
        const end = fade.offsetTop + fade.offsetHeight - el.offsetHeight;
        p = Math.min(1, Math.max(0, window.scrollY / Math.max(1, end)));
      }
      el.style.setProperty("--p", p.toFixed(3));
    };
    const schedule = () => {
      if (!frame) frame = requestAnimationFrame(update);
    };
    update();
    window.addEventListener("scroll", schedule, { passive: true });
    window.addEventListener("resize", schedule);
    // Loading states swap the banner in and out without a scroll event.
    const observer = new MutationObserver(schedule);
    observer.observe(document.body, { childList: true, subtree: true });
    return () => {
      window.removeEventListener("scroll", schedule);
      window.removeEventListener("resize", schedule);
      observer.disconnect();
      if (frame) cancelAnimationFrame(frame);
    };
  }, [pathname]);

  const search = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const value = query.trim();
    if (!value) return;
    setQuery("");
    router.push(`/search?q=${encodeURIComponent(value)}`);
  };

  const links = TABS.map((tab) => (
    <Link
      key={tab.href}
      href={tab.href}
      className={tab.match(pathname) ? "active" : undefined}
      aria-current={tab.match(pathname) ? "page" : undefined}
    >
      {tab.label}
    </Link>
  ));

  return (
    <header ref={header} className="header">
      <div className="header-inner">
        <Link className="brand" href="/" aria-label="던전 앤 볼 홈">
          <Image src="/site/logo-small.webp" alt="" width={66} height={44} priority />
          <span>던전 앤 볼</span>
        </Link>
        <nav className="nav" aria-label="주 메뉴">{links}</nav>
        <div className="header-right">
          <form className="search" role="search" onSubmit={search}>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="#fff" strokeWidth="2.4" strokeLinecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7" /><path d="m20 20-3.5-3.5" /></svg>
            <input
              value={query}
              onChange={(event) => setQuery(event.target.value)}
              placeholder="닉네임으로 전적 검색"
              aria-label="닉네임으로 전적 검색"
              autoComplete="off"
              maxLength={50}
            />
          </form>
          <Link className={`btn-download-sm${pathname.startsWith("/download") ? " active" : ""}`} href="/download">
            다운로드
          </Link>
          <button
            type="button"
            className="menu-toggle"
            aria-label={menuOpen ? "메뉴 닫기" : "메뉴 열기"}
            aria-expanded={menuOpen}
            onClick={() => setMenuOpen((open) => !open)}
          >
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" aria-hidden="true"><path d="M4 7h16M4 12h16M4 17h16" /></svg>
          </button>
        </div>
      </div>
      <nav className={`mobile-nav${menuOpen ? " open" : ""}`} aria-label="모바일 메뉴">{links}</nav>
    </header>
  );
}
