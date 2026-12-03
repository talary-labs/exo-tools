import { Tabs as ExoTabs, type TabItem as ExoTabItem } from "@exo/ui";

export type ReviewTab = "pullRequest" | "changed" | "repo" | "commits" | "conversation";

export type TabItem = ExoTabItem<ReviewTab>;

/** The review's tabs, as on a GitHub pull request. */
export function Tabs({ tabs, current, onChange }: { tabs: TabItem[]; current: ReviewTab; onChange: (tab: ReviewTab) => void }) {
  return <ExoTabs tabs={tabs} current={current} onChange={onChange} label="Review sections" />;
}
