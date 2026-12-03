import { useCallback, useEffect, useRef, useState } from "react";
import { selectedFileFromSearch } from "../lib/location";
import { pointerFromSearch, pointerHref, samePointer, withoutPointer, type Pointer } from "../pointers/pointer";
import { replaceUrl } from "./replaceUrl";

interface PointerOptions {
  selected: string | null;
  setSelected: (path: string) => void;
  /** Opens a file on the files tab, in the whole repo tree when the branch did not change it; must be stable. */
  openFile: (path: string) => void;
}

/** The lines the page URL points at. */
export function usePointer({ selected, setSelected, openFile }: PointerOptions) {
  const [pointer, setPointer] = useState<Pointer | null>(() => pointerFromSearch(window.location.search));

  const pointerRef = useRef(pointer);
  pointerRef.current = pointer;

  const clearPointer = useCallback(() => {
    setPointer(null);
    replaceUrl(withoutPointer(window.location.href));
  }, []);

  const showPointer = useCallback(
    (next: Pointer) => {
      setPointer((current) => (samePointer(current, next) ? current : next));
      openFile(next.file);
    },
    [openFile],
  );

  useEffect(() => {
    const onPopState = () => {
      const next = pointerFromSearch(window.location.search);
      if (next !== null) {
        showPointer(next);
        return;
      }
      setPointer(null);
      const file = selectedFileFromSearch(window.location.search);
      if (file !== null) setSelected(file);
    };
    window.addEventListener("popstate", onPopState);
    return () => window.removeEventListener("popstate", onPopState);
  }, [showPointer, setSelected]);

  // Opening another file, from the tree, the keyboard or a refresh, leaves the pointed lines behind.
  useEffect(() => {
    const current = pointerRef.current;
    if (current !== null && selected !== null && selected !== current.file) clearPointer();
  }, [selected, clearPointer]);

  /** Opens the pointer's lines, as its link would. */
  const pickPointer = useCallback(
    (next: Pointer) => {
      window.history.pushState(null, "", pointerHref(window.location.href, next));
      showPointer(next);
    },
    [showPointer],
  );

  return { pointer, pointerRef, clearPointer, pickPointer };
}
