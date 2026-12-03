export function isMac(nav: Pick<Navigator, "platform"> & { userAgentData?: { platform?: string } } = navigator): boolean {
  const platform = nav.userAgentData?.platform ?? nav.platform ?? "";
  return /^mac/i.test(platform);
}

export const saveKeyLabel = () => (isMac() ? "Cmd+Enter" : "Ctrl+Enter");
