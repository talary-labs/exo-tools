import { Dialog } from "@exo/ui";
import { useEffect, useState } from "react";
import { api } from "../api/client";
import type { Evidence, RowsPage } from "../api/types";
import { cellText } from "./parts";

const pageSize = 100;

/** Every saved row of a piece of evidence, a page at a time, with a filter. */
export function RowsDialog({ evidence, onClose }: { evidence: Evidence; onClose: () => void }) {
  const [page, setPage] = useState<RowsPage | null>(null);
  const [offset, setOffset] = useState(0);
  const [filter, setFilter] = useState("");
  const [applied, setApplied] = useState("");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let current = true;
    api
      .getRows(evidence.id, offset, pageSize, applied || null)
      .then((rows) => current && setPage(rows))
      .catch((failure: unknown) => current && setError(failure instanceof Error ? failure.message : String(failure)));
    return () => {
      current = false;
    };
  }, [evidence.id, offset, applied]);

  return (
    <Dialog title={`Rows of ${evidence.title}`} onClose={onClose} className="rows-dialog">
      <form
        className="rows-filter"
        onSubmit={(event) => {
          event.preventDefault();
          setOffset(0);
          setApplied(filter.trim());
        }}
      >
        <input aria-label="Show only rows that contain" placeholder="Show only rows that contain…" value={filter} onChange={(e) => setFilter(e.target.value)} />
        <button title="Show only the rows that contain this text" type="submit" className="secondary">
          Filter
        </button>
        <span className="spacer" />
        {page && (
          <span className="hint">
            {page.matched === page.total ? `${page.total} rows` : `${page.matched} of ${page.total} rows`}
            {evidence.capped && " · capped: more rows exist"}
          </span>
        )}
      </form>
      {error && <div className="warning">{error}</div>}
      {page && (
        <div className="rows-scroll">
          <table className="rows-table">
            <thead>
              <tr>
                <th>#</th>
                {page.columns.map((c) => (
                  <th key={c.name}>{c.name}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {page.rows.map((row, i) => (
                <tr key={offset + i}>
                  <td className="hint">{offset + i + 1}</td>
                  {row.map((cell, j) => (
                    <td key={j}>{cellText(cell)}</td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {page && page.matched > pageSize && (
        <div className="rows-paging">
          <button title="Show the rows before these" type="button" className="secondary" disabled={offset === 0} onClick={() => setOffset(Math.max(0, offset - pageSize))}>
            Previous
          </button>
          <span className="hint">
            {offset + 1} to {Math.min(offset + pageSize, page.matched)}
          </span>
          <button title="Show the rows after these" type="button" className="secondary" disabled={offset + pageSize >= page.matched} onClick={() => setOffset(offset + pageSize)}>
            Next
          </button>
        </div>
      )}
      <p className="hint">
        Saved on this machine: <code>{evidence.dataFile}</code>
      </p>
    </Dialog>
  );
}
