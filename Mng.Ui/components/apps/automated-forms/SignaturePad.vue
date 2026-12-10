<script setup lang="ts">
import { onMounted, ref } from 'vue';

const canvas = ref<HTMLCanvasElement | null>(null);
const hasInk = ref(false);
let drawing = false;

function point(event: PointerEvent) {
  const node = canvas.value;
  if (!node) return { x: 0, y: 0 };
  const rect = node.getBoundingClientRect();
  return {
    x: (event.clientX - rect.left) * (node.width / rect.width),
    y: (event.clientY - rect.top) * (node.height / rect.height),
  };
}

function down(event: PointerEvent) {
  const node = canvas.value;
  const context = node?.getContext('2d');
  if (!node || !context) return;
  drawing = true;
  node.setPointerCapture(event.pointerId);
  const place = point(event);
  context.beginPath();
  context.moveTo(place.x, place.y);
}

function move(event: PointerEvent) {
  if (!drawing) return;
  const context = canvas.value?.getContext('2d');
  if (!context) return;
  const place = point(event);
  context.lineTo(place.x, place.y);
  context.stroke();
  hasInk.value = true;
}

function up() {
  drawing = false;
}

function prepare() {
  const node = canvas.value;
  const context = node?.getContext('2d');
  if (!node || !context) return;
  context.fillStyle = '#ffffff';
  context.fillRect(0, 0, node.width, node.height);
  context.strokeStyle = '#0f172a';
  context.lineWidth = 2.6;
  context.lineCap = 'round';
  context.lineJoin = 'round';
}

function clear() {
  prepare();
  hasInk.value = false;
}

function png(): string {
  return canvas.value?.toDataURL('image/png') || '';
}

onMounted(prepare);
defineExpose({ clear, png, hasInk });
</script>

<template>
  <canvas
    ref="canvas"
    width="640"
    height="200"
    class="pad"
    @pointerdown="down"
    @pointermove="move"
    @pointerup="up"
    @pointercancel="up"
  />
</template>

<style scoped>
.pad {
  width: 100%;
  height: 160px;
  touch-action: none;
  border: 1px solid #cbd5e1;
  border-radius: 12px;
  background: #fff;
  cursor: crosshair;
}
</style>
