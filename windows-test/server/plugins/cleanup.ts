import { cleanup } from "../lib/core";
export default defineNitroPlugin((nitro) => {
  const clock = setInterval(
    () => cleanup().catch(() => console.error("cleanup failed")),
    60000,
  );
  clock.unref();
  nitro.hooks.hook("close", async () => {
    clearInterval(clock);
  });
});
