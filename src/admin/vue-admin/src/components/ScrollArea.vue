<template>
  <div class="scroll-area" :style="scrollStyle">
    <slot></slot>
  </div>
</template>

<script>
/**
 * 通用滚动容器
 * 替代仅支持 Vue 2 的 vue-perfect-scrollbar
 */
export default {
  name: "scroll-area",
  props: {
    settings: {
      type: Object,
      default: () => ({})
    },
    style: [Object, Array, String]
  },
  computed: {
    scrollStyle() {
      return [
        { overflow: "auto" },
        this.style
      ];
    }
  }
};
</script>

<style>
.scroll-area {
  position: relative;
}
</style>
