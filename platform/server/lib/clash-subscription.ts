import { stringify } from "yaml";

/** An explicit .yaml suffix maps to the same device token and forces YAML output. */
export function subscriptionToken(value: string): { secret: string; clash: boolean } {
  const match = /^([0-9a-f]{64})\.yaml$/.exec(value);
  return match ? { secret: match[1]!, clash: true } : { secret: value, clash: false };
}

/** Serialize a complete Mihomo configuration as conventional YAML, not JSON. */
export function clashYaml(config: object): string {
  return stringify(config, { lineWidth: 0 });
}
