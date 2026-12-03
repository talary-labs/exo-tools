import type { LineRange } from "../comments/threads";

/** Stands in for the diff and code views in tests: a few line rows and the pointed range. */
export function TestLines({ kind, path, pointer }: { kind: "diff" | "code"; path: string; pointer: LineRange | null | undefined }) {
  return (
    <div>
      <span data-testid="pointer">{pointer ? `${kind} ${path} ${pointer.side}:${pointer.startLine}-${pointer.endLine}` : `${kind} ${path} none`}</span>
      <table>
        <tbody>
          {[1, 2, 3, 4, 5, 6, 10].map((n) => (
            <tr key={n} data-line={n}>
              <td className="diff-line-new-num" data-side="new">
                <span data-line-num={n}>{n}</span>
              </td>
              <td className="diff-line-new-content" data-side="new">
                <span data-testid={`line-${n}`}>line {n}</span>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
