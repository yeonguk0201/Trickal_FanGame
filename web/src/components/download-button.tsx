import { SITE } from "@/lib/site-config";

export function DownloadIcon() {
  return (
    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d="M12 4v11m0 0-4.5-4.5M12 15l4.5-4.5M5 20h14" />
    </svg>
  );
}

// The build link (docs/38 G1). Until it is set the button stays visible but disabled.
export default function DownloadButton() {
  if (!SITE.downloadUrl) {
    return (
      <span className="btn-primary is-disabled" aria-disabled="true">
        <DownloadIcon />
        다운로드 준비 중
      </span>
    );
  }
  return (
    <a className="btn-primary" href={SITE.downloadUrl}>
      <DownloadIcon />
      Windows 다운로드
    </a>
  );
}
