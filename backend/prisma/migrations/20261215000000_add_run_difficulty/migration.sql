-- AlterTable
ALTER TABLE "runs" ADD COLUMN     "difficulty" VARCHAR(32) NOT NULL DEFAULT 'difficulty-normal';

-- CreateIndex
CREATE INDEX "runs_difficulty_idx" ON "runs"("difficulty");
