/** Generate a Shadowrocket-specific subscription URL without losing existing query parameters. */
export function shadowrocketSubscription(url: string): string {
  const subscription = new URL(url);
  subscription.searchParams.set("format", "shadowrocket");
  return subscription.href;
}

/** Shadowrocket accepts a Base64-encoded subscription URL in its add/sub scheme. */
export function shadowrocketImportLink(url: string): string {
  const encoded = btoa(shadowrocketSubscription(url));
  return `shadowrocket://add/sub://${encoded}?remark=OLVU`;
}

/** Clash Mi receives an explicit .yaml URL instead of the legacy JSON-compatible endpoint. */
export function clashSubscription(url: string): string {
  const subscription = new URL(url);
  if (!subscription.pathname.endsWith(".yaml")) subscription.pathname += ".yaml";
  subscription.searchParams.delete("format");
  return subscription.href;
}

export function clashImportLink(url: string): string {
  return `clashmi://install-config?url=${encodeURIComponent(clashSubscription(url))}&name=OLVU`;
}
