<script setup lang="ts">
import { usePortal } from "~/stores/portal";
const route = useRoute(),
  p = usePortal();
const labels: Record<string, string[]> = {
  login: ["登录", "Sign in"],
  register: ["创建账号", "Create account"],
  verify: ["验证邮箱", "Verify email"],
  reset: ["设置新密码", "Reset password"],
  resend: ["重发验证邮件", "Resend verification"],
  forgot: ["找回密码", "Forgot password"],
};
const mode = ref(
  Object.hasOwn(labels, String(route.query.mode))
    ? String(route.query.mode)
    : "login",
);
const email = ref(""),
  password = ref(""),
  invite = ref(String(route.query.invite || "")),
  code = ref(""),
  notice = ref("");
onMounted(() => {
  code.value = location.hash.slice(1);
  if (code.value)
    history.replaceState({}, "", location.pathname + location.search);
});
function change(m: string) {
  mode.value = m;
  notice.value = "";
  password.value = "";
}
function submit() {
  p.run(async () => {
    const m = mode.value;
    const r = await p.api("auth/" + m, {
      email: email.value,
      password: password.value || undefined,
      invite: invite.value || undefined,
      code: code.value,
    });
    if (m === "login") {
      await navigateTo({
        path: "/account",
        query: { plan: route.query.plan, months: route.query.months },
      });
      return;
    }
    change("login");
    notice.value =
      r.message || p.t("操作成功，请登录", "All set. Please sign in.");
  });
}
</script>
<template>
  <main class="auth wrap">
    <form class="box" @submit.prevent="submit">
      <div v-if="mode === 'login'" class="actions mb-4">
        <button
          type="button"
          class="btn subtle"
          @click="email = 'user@example.test'"
        >
          填入用户邮箱</button
        ><button
          type="button"
          class="btn subtle"
          @click="email = 'admin@example.test'"
        >
          填入管理员邮箱
        </button>
      </div>
      <p class="kicker">VELA / ACCOUNT</p>
      <h2>{{ labels[mode][p.en ? 1 : 0] }}</h2>
      <p class="quiet" v-if="notice">{{ notice }}</p>
      <label v-if="!['reset', 'verify'].includes(mode)"
        >{{ p.t("邮箱", "Email")
        }}<input v-model="email" type="email" autocomplete="email" required
      /></label>
      <label v-if="['register', 'login', 'reset'].includes(mode)"
        >{{ p.t("密码（至少 10 位）", "Password (10+ characters)")
        }}<input
          v-model="password"
          minlength="10"
          maxlength="120"
          type="password"
          :autocomplete="mode === 'login' ? 'current-password' : 'new-password'"
          required
      /></label>
      <label v-if="mode === 'register'"
        >{{ p.t("邀请码（选填）", "Invitation code (optional)")
        }}<input v-model="invite"
      /></label>
      <p v-if="mode === 'verify'">
        {{
          p.t("请点击下方按钮确认邮箱。", "Click below to verify your email.")
        }}
      </p>
      <button class="btn w-full mt-6" :disabled="p.busy">
        {{ labels[mode][p.en ? 1 : 0] }}　→
      </button>
      <div class="flex flex-wrap gap-4 mt-5 text-sm">
        <button
          type="button"
          v-for="m in mode === 'login'
            ? ['register', 'forgot', 'resend']
            : ['login']"
          :key="m"
          @click="change(m)"
        >
          {{ labels[m][p.en ? 1 : 0] }}
        </button>
      </div>
    </form>
  </main>
</template>
