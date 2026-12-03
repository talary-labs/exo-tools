import { useState } from "react";
import { urls } from "../api/client";
import type { ReviewFile, Side } from "../api/types";

/** Files the page shows as pictures, matching the server's list. */
export const isImage = (path: string) => /\.(png|jpe?g|gif|webp|bmp|ico|avif|svg)$/i.test(path);

export const isSvg = (path: string) => /\.svg$/i.test(path);

interface ImageCompareProps {
  reviewId: string;
  path: string;
  /** Null for an unchanged file opened from the whole repo. */
  change: ReviewFile | null;
}

/** The image before and after the change, side by side; one picture when only one side exists. */
export function ImageCompare({ reviewId, path, change }: ImageCompareProps) {
  const base = change?.baseBlob ? { side: "base" as const, path: change.oldPath ?? path, blob: change.baseBlob } : null;
  const head = change === null ? { side: "head" as const, path, blob: undefined } : change.headBlob ? { side: "head" as const, path, blob: change.headBlob } : null;
  const both = base !== null && head !== null;

  return (
    <div className="image-compare">
      {base && <ImageSide reviewId={reviewId} label={both ? "Before" : "Deleted"} {...base} />}
      {head && <ImageSide reviewId={reviewId} label={both ? "After" : change === null ? null : "Added"} {...head} />}
    </div>
  );
}

interface ImageSideProps {
  reviewId: string;
  path: string;
  side: Side;
  blob: string | undefined;
  label: string | null;
}

function ImageSide({ reviewId, path, side, blob, label }: ImageSideProps) {
  const [size, setSize] = useState<{ width: number; height: number } | null>(null);
  const [failed, setFailed] = useState(false);

  return (
    <figure className={`image-side image-side-${side}`}>
      {(label || size) && (
        <figcaption>
          {label && <span className="image-side-label">{label}</span>}
          {size && (
            <span className="hint">
              {size.width} × {size.height}
            </span>
          )}
        </figcaption>
      )}
      {failed ? (
        <div className="pane-message">Could not show this image.</div>
      ) : (
        // An <img> never runs an SVG's scripts or loads what it links to.
        <img
          src={urls.image(reviewId, path, side, blob)}
          alt={`${path} (${side === "base" ? "before" : "after"})`}
          onLoad={(e) => setSize({ width: e.currentTarget.naturalWidth, height: e.currentTarget.naturalHeight })}
          onError={() => setFailed(true)}
        />
      )}
    </figure>
  );
}
