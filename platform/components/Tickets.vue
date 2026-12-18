<script setup lang="ts">
import { usePortal, date } from "~/stores/portal";
const props = defineProps<{ staff?: boolean }>(),
  p = usePortal();
const rows = ref<any[]>([]),
  page = ref(1),
  draft = ref(""),
  replies = reactive<Record<string, string>>({});
async function load(n = page.value) {
  rows.value = await p.api(
    "tickets/" + (props.staff ? "queue" : "mine") + "?page=" + n,
  );
  page.value = n;
}
onMounted(() => p.init(load));
function send(id?: string) {
  p.run(async () => {
    await p.api(
      id ? "tickets/reply" : "tickets/create",
      id ? { id, reply: replies[id] } : { text: draft.value },
    );
    draft.value = "";
    await load(1);
    p.tell(p.t("已发送", "Sent"));
  });
}
</script>
<template>
  <section class="space-y-4">
    <form v-if="!staff" class="box" @submit.prevent="send()">
      <h3>{{ p.t("联系客服", "Contact support") }}</h3>
      <p class="quiet">
        {{
          p.t(
            "请描述遇到的问题。不要发送密码、订阅链接或私钥。",
            "Describe your issue. Never share passwords, subscription URLs or private keys.",
          )
        }}
      </p>
      <textarea
        v-model.trim="draft"
        required
        maxlength="1500"
        rows="4"
        :aria-label="p.t('问题', 'Message')"
      />
      <button class="btn mt-4" :disabled="p.busy || !draft">
        {{ p.t("提交工单", "Send request") }}
      </button>
    </form>
    <div class="heading">
      <b>{{ p.t("工单记录", "Requests") }}</b
      ><button class="btn subtle small" @click="p.run(() => load())">
        {{ p.t("刷新", "Refresh") }}
      </button>
    </div>
    <p v-if="!rows.length" class="quiet">
      {{ p.t("暂无记录", "No requests") }}
    </p>
    <article v-for="r in rows" :key="r.id" class="box space-y-3">
      <div class="heading">
        <b>{{ r.member?.email || date(r.created) }}</b
        ><span class="badge">{{
          r.reply ? p.t("已回复", "Answered") : p.t("待处理", "Open")
        }}</span>
      </div>
      <small v-if="staff">{{ date(r.created) }}</small>
      <p class="whitespace-pre-wrap">{{ r.text }}</p>
      <div
        v-if="r.reply"
        class="rounded-xl bg-emerald-50 p-4 whitespace-pre-wrap"
      >
        <small class="block"
          >{{ p.t("客服回复", "Support") }} · {{ date(r.answered) }}</small
        >{{ r.reply }}
      </div>
      <form v-else-if="staff" @submit.prevent="send(r.id)">
        <textarea
          aria-label="回复"
          required
          maxlength="1500"
          v-model.trim="replies[r.id]"
        /><button :disabled="p.busy || !replies[r.id]" class="btn small mt-3">
          回复并完成
        </button>
      </form>
    </article>
    <div class="actions">
      <button :disabled="page === 1" @click="p.run(() => load(page - 1))">
        ←</button
      >{{ page
      }}<button
        :disabled="rows.length < 20"
        @click="p.run(() => load(page + 1))"
      >
        →
      </button>
    </div>
  </section>
</template>
