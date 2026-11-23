BEGIN;

ALTER TABLE ai_analysis_result ADD COLUMN IF NOT EXISTS report_id uuid REFERENCES report(report_id) ON DELETE CASCADE;

ALTER TABLE ai_analysis_result DROP CONSTRAINT IF EXISTS ai_analysis_result_analysis_type_check;
ALTER TABLE ai_analysis_result ADD CONSTRAINT ai_analysis_result_analysis_type_check
    CHECK (analysis_type IN ('spam_detection', 'danger_assessment', 'content_moderation', 'report_moderation'));

CREATE UNIQUE INDEX IF NOT EXISTS ux_ai_analysis_report_id
    ON ai_analysis_result (report_id) WHERE report_id IS NOT NULL;

COMMIT;
