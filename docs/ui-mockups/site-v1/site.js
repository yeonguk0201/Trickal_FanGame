// 던전 앤 볼 사이트 시안 v1: 공통 헤더·푸터를 그리고 스크롤에 따라 헤더를 진하게 한다.
// <body data-page="home|records|rankings|statistics|feedback|download">
(() => {
  const page = document.body.dataset.page;
  const tabs = [
    ["home", "홈", "home.html"],
    ["records", "전적", "records.html"],
    ["rankings", "랭킹", "rankings.html"],
    ["statistics", "통계", "statistics.html"],
    ["feedback", "피드백", "feedback.html"],
  ];
  const links = tabs
    .map(([id, label, href]) => `<a href="${href}"${id === page || (page === "user" && id === "records") ? ' class="active"' : ""}>${label}</a>`)
    .join("");

  document.body.insertAdjacentHTML("afterbegin", `
<header class="header">
  <div class="header-inner">
    <a class="brand" href="home.html"><img src="assets/logo.png" alt=""><span>던전 앤 볼</span></a>
    <nav class="nav" aria-label="주 메뉴">${links}</nav>
    <div class="header-right">
      <form class="search" action="records.html" role="search" aria-label="닉네임 전적 검색">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="2.4" stroke-linecap="round"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>
        <input name="q" placeholder="닉네임으로 전적 검색" autocomplete="off">
      </form>
      <a class="btn-download-sm${page === "download" ? " active" : ""}" href="download.html">다운로드</a>
      <button class="menu-toggle" aria-label="메뉴 열기">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round"><path d="M4 7h16M4 12h16M4 17h16"/></svg>
      </button>
    </div>
  </div>
  <nav class="mobile-nav" aria-label="모바일 메뉴">${links}</nav>
</header>`);

  document.body.insertAdjacentHTML("beforeend", `
<footer>
  <div class="inner">
    <span>던전 앤 볼은 트릭컬 비공식 팬게임입니다. 원작의 권리는 원저작권자에게 있습니다.</span>
    <nav><a href="download.html">다운로드</a><a href="#">크레딧</a><a href="feedback.html">피드백</a></nav>
  </div>
</footer>`);

  const header = document.querySelector(".header");
  header.querySelector(".menu-toggle").addEventListener("click", () => {
    header.querySelector(".mobile-nav").classList.toggle("open");
  });

  // 헤더 진하기: [data-fade] 요소의 아래 끝(크림 배경 시작)에 헤더 아래 끝이 닿을 때 --p = 1.
  const fade = document.querySelector("[data-fade]");
  const update = () => {
    if (!fade) { header.style.setProperty("--p", "1"); return; }
    const end = fade.offsetTop + fade.offsetHeight - header.offsetHeight;
    const p = Math.min(1, Math.max(0, window.scrollY / Math.max(1, end)));
    header.style.setProperty("--p", p.toFixed(3));
  };
  addEventListener("scroll", update, { passive: true });
  addEventListener("resize", update);
  update();

  // 모달 공통: data-open="id"로 열고, data-close 또는 바깥 클릭·Esc로 닫는다.
  document.addEventListener("click", (e) => {
    const opener = e.target.closest("[data-open]");
    if (opener) { e.preventDefault(); document.getElementById(opener.dataset.open)?.classList.add("open"); return; }
    if (e.target.closest("[data-close]") || e.target.classList.contains("modal-back")) {
      e.target.closest(".modal-back")?.classList.remove("open");
    }
  });
  addEventListener("keydown", (e) => {
    if (e.key === "Escape") document.querySelectorAll(".modal-back.open").forEach((m) => m.classList.remove("open"));
  });

  // 분절 버튼(.seg): 같은 묶음 안에서 하나만 켠다.
  document.querySelectorAll(".seg").forEach((seg) => {
    seg.addEventListener("click", (e) => {
      const b = e.target.closest("button");
      if (!b) return;
      seg.querySelectorAll("button").forEach((x) => x.classList.toggle("on", x === b));
      seg.dispatchEvent(new CustomEvent("seg-change", { detail: b.dataset.value, bubbles: true }));
    });
  });
})();
