"use client";

import Image from "next/image";
import { useState } from "react";
import { SITE } from "@/lib/site-config";
import styles from "@/app/home.module.css";

// Click-to-load YouTube embed: the player loads only after the visitor asks for it.
export default function IntroVideo() {
  const [playing, setPlaying] = useState(false);
  const videoId = SITE.introVideoId;

  if (videoId && playing) {
    return (
      <div className={styles.video}>
        <iframe
          src={`https://www.youtube-nocookie.com/embed/${encodeURIComponent(videoId)}?autoplay=1&rel=0`}
          title="던전 앤 볼 소개 영상"
          allow="autoplay; encrypted-media; picture-in-picture"
          allowFullScreen
        />
      </div>
    );
  }

  return (
    <div className={styles.video}>
      <Image src="/site/intro-thumbnail.webp" alt="던전 앤 볼 소개 영상 썸네일" fill sizes="(max-width: 1080px) 100vw, 700px" priority />
      <div className={styles.videoShade} />
      {videoId ? (
        <button type="button" className={styles.play} aria-label="소개 영상 재생" onClick={() => setPlaying(true)}>
          <svg width="30" height="30" viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5v14l11-7z" fill="#63264d" /></svg>
        </button>
      ) : null}
      <span className={styles.videoLabel}>{videoId ? "소개 영상" : "소개 영상 공개 예정"}</span>
    </div>
  );
}
