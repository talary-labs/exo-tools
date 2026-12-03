/** "PR 123", as a link to the pull request in Azure DevOps when its address is known. */
export function PullRequestLink({ id, url }: { id: number; url: string | null }) {
  return url ? (
    <a href={url} target="_blank" rel="noreferrer" className="pull-request-link" title="Open the pull request in Azure DevOps in a new tab">
      PR {id}
    </a>
  ) : (
    <>PR {id}</>
  );
}
