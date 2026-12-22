<script setup lang="ts">
const props=defineProps<{modelValue:string}>();
const emit=defineEmits<{(e:"update:modelValue",value:string):void}>();
const region=computed(()=>/^\[([A-Z]{2})\]/.exec(props.modelValue || "")?.[1] || "");
const plain=computed(()=>(props.modelValue||"").replace(/^\[[A-Z]{2}\]\s*/,""));
function change(code:string,value:string){
 emit("update:modelValue", (code?"["+code+"] ":"")+value.trimStart())
}
</script>
<template>
<div class="grid gap-2">
<label>国家或地区<select :value="region" @change="change(($event.target as HTMLSelectElement).value,plain)">
<option value="">按节点名称识别</option><option value="TW">台湾</option><option value="HK">香港</option><option value="JP">日本</option><option value="SG">新加坡</option><option value="US">美国</option><option value="KR">韩国</option><option value="GB">英国</option><option value="DE">德国</option><option value="FR">法国</option><option value="CA">加拿大</option><option value="AU">澳大利亚</option><option value="CN">中国大陆</option><option value="MO">澳门</option><option value="IN">印度</option><option value="NL">荷兰</option><option value="MY">马来西亚</option><option value="TH">泰国</option><option value="VN">越南</option><option value="PH">菲律宾</option><option value="ID">印度尼西亚</option></select></label>
<label>节点名称<input required pattern=".*[^ ].*" placeholder="例如 东京 01" :maxlength="region?55:60" :value="plain" @input="change(region,($event.target as HTMLInputElement).value)" /></label>
<small v-if="region">以 [{{ region }}] 标记地区，RC3 自动隐藏标记。</small>
</div>
</template>
