import { Dialog } from "../lib/Dialog";
import { isMac, shortcutHelp } from "./shortcuts";

/** The shortcut list as a modal dialog; "?" closes it as well as opening it. */
export function HelpOverlay({ onClose }: { onClose: () => void }) {
  return (
    <Dialog title="Keyboard shortcuts" onClose={onClose} closeKeys={["?"]}>
      <table className="help-table">
        <tbody>
          {shortcutHelp(isMac()).map((item) => (
            <tr key={item.action}>
              <td>
                {item.keys.map((key, i) => (
                  <span key={key}>
                    {i > 0 && " / "}
                    <kbd>{key}</kbd>
                  </span>
                ))}
              </td>
              <td>{item.action}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className="help-note">Single-key shortcuts are off while you type in a text box.</p>
    </Dialog>
  );
}
