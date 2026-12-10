-- CreateTable
CREATE TABLE "feedback_posts" (
    "id" UUID NOT NULL,
    "kind" VARCHAR(16) NOT NULL,
    "title" VARCHAR(60) NOT NULL,
    "body" TEXT NOT NULL,
    "is_private" BOOLEAN NOT NULL DEFAULT false,
    "password_hash" VARCHAR(160) NOT NULL,
    "nickname" VARCHAR(20),
    "game_version" VARCHAR(32),
    "is_hidden" BOOLEAN NOT NULL DEFAULT false,
    "created_at" TIMESTAMPTZ(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT "feedback_posts_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE INDEX "feedback_posts_visible_created_at_idx" ON "feedback_posts"("is_hidden", "created_at" DESC);

-- CreateIndex
CREATE INDEX "feedback_posts_kind_created_at_idx" ON "feedback_posts"("kind", "created_at" DESC);
