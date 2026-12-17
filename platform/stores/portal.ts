import { defineStore } from "pinia";
let renewal: Promise<any> | undefined;
export const usePortal = defineStore("portal", () => {
  const data = ref<any>(null),
    message = ref(""),
    bad = ref(false),
    busy = ref(false),
    en = ref(false);
  const t = (zh: string, eng: string) => (en.value ? eng : zh);
  let timer: any;
  function tell(text: string, error = false) {
    message.value = text;
    bad.value = error;
    clearTimeout(timer);
    timer = setTimeout(() => (message.value = ""), 5000);
  }
  async function api(path: string, body?: any, retry = true): Promise<any> {
    try {
      const result = await fetch(
        "/api/" + path,
        body === undefined
          ? { cache: "no-store" }
          : {
              method: "POST",
              headers: { "Content-Type": "application/json" },
              body: JSON.stringify(body),
            },
      );
      if (result.status === 401 && retry && !path.startsWith("auth/")) {
        if (!renewal)
          renewal = api("auth/refresh", {}, false).finally(
            () => (renewal = undefined),
          );
        try {
          await renewal;
        } catch {
          data.value = null;
          await navigateTo("/auth");
          throw Error("请重新登录");
        }
        return api(path, body, false);
      }
      const content = await result.json();
      if (!result.ok)
        throw Error(content.data?.message || content.message || "请求失败");
      return content;
    } catch (e: any) {
      throw Error(e.message || "暂时无法连接");
    }
  }
  async function init(job: () => Promise<any>) {
    try {
      await job();
    } catch (e: any) {
      tell(e.message, true);
    }
  }
  async function run(job: () => Promise<any>) {
    if (busy.value) return;
    busy.value = true;
    try {
      return await job();
    } catch (e: any) {
      tell(e.message, true);
    } finally {
      busy.value = false;
    }
  }
  async function copy(value: string) {
    try {
      await navigator.clipboard.writeText(value);
      tell(t("已复制", "Copied"));
    } catch {
      window.prompt(t("请手动复制", "Copy this value"), value);
    }
  }
  async function logout() {
    await api("auth/logout", {});
    data.value = null;
    await navigateTo("/");
  }
  return {
    api,
    data,
    init,
    run,
    busy,
    message,
    bad,
    tell,
    copy,
    en,
    t,
    logout,
  };
});
export const money = (fen: number) => "¥" + (Number(fen) / 100).toFixed(2);
export const date = (s: string) =>
  s ? new Date(s).toLocaleString("zh-CN", { hour12: false }) : "—";
export const gb = (n: string) => (Number(n) / 1073741824).toFixed(2) + " GiB";
export const status = (s: string) =>
  (
    ({
      PENDING: "待付款",
      CANCELLED: "已取消",
      PAID: "已支付",
      EXPIRED: "已过期",
      REVIEW: "待复核",
      REFUNDED: "已退款",
      REQUESTED: "待审核",
      APPROVED: "待打款",
      REJECTED: "已拒绝",
      USDT: "USDT · TRC20",
      WECHAT: "微信支付",
      ALIPAY: "支付宝",
    }) as Record<string, string>
  )[s] || s;
