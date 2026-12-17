<script setup lang="ts">
import { usePortal, money } from "~/stores/portal";
const props = defineProps<{
  plans: any[];
  cycle?: number;
  selectedId?: string;
  checkout?: boolean;
  locked?: boolean;
}>();
const emit = defineEmits(["choose", "update:cycle"]);
const localCycle = ref(1);
const m = computed(() => props.cycle ?? localCycle.value),
  p = usePortal();
function change(v: number) {
  if (props.locked) return;
  localCycle.value = v;
  emit("update:cycle", v);
}
function pick(plan: any) {
  if (!props.locked) emit("choose", plan, m.value);
}
</script>
<template>
  <section id="plans">
    <div class="flex flex-wrap items-end justify-between gap-6 mb-7">
      <div>
        <p class="kicker">MEMBERSHIP</p>
        <h2>{{ p.t("选择适合你的套餐", "Choose your plan") }}</h2>
      </div>
      <div class="switch">
        <button
          v-for="v in [1, 3, 12]"
          :key="v"
          :class="{ on: m === v }"
          :disabled="locked"
          :aria-pressed="m === v"
          @click="change(v)"
        >
          {{
            v === 1
              ? p.t("月付", "Monthly")
              : v === 3
                ? p.t("季付", "Quarterly")
                : p.t("年付", "Annual")
          }}
        </button>
      </div>
    </div>
    <div class="grid md:grid-cols-3 gap-5">
      <article
        v-for="(a, i) in plans"
        :key="a.id"
        class="box price"
        :class="{
          feature: checkout ? selectedId === a.id : i === 1,
          'cursor-pointer': checkout,
        }"
        @click="checkout && pick(a)"
      >
        <div class="flex justify-between items-center">
          <h3>{{ a.title }}</h3>
          <span v-if="checkout && selectedId === a.id" class="badge">{{
            p.t("已选中", "Selected")
          }}</span>
          <span v-else-if="!checkout && i === 1" class="badge">{{
            p.t("推荐", "Popular")
          }}</span>
        </div>
        <p class="mt-1 opacity-70">{{ a.summary }}</p>
        <p class="text-4xl font-bold tracking-tight my-7">
          {{ money(m === 1 ? a.monthly : m === 3 ? a.quarterly : a.yearly) }}
          <small class="text-sm font-normal"
            >/ {{ m }} {{ p.t("个月", "mo") }}</small
          >
        </p>
        <p>✓　{{ a.gib * m }} GiB {{ p.t("周期总流量", "total data") }}</p>
        <p>✓　{{ a.slots }} {{ p.t("台设备", "devices") }}</p>
        <p>✓　{{ p.t("节点等级", "Node tier") }} ≤ {{ a.tier }}</p>
        <button
          type="button"
          class="btn mt-6 w-full"
          :disabled="locked"
          :aria-pressed="checkout ? selectedId === a.id : undefined"
          @click.stop="pick(a)"
        >
          {{
            checkout && selectedId === a.id
              ? p.t("已选择 ✓", "Selected ✓")
              : p.t("选择套餐 →", "Choose plan →")
          }}
        </button>
      </article>
    </div>
    <p v-if="!plans?.length" class="quiet">暂无在售套餐</p>
  </section>
</template>
