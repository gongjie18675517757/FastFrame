<template>
  <v-input
    density="compact"
    class="v-input__slot_checkbox_container v-text-field"
    style="margin-top: 0px"
    :disabled="disabled"
  >
    <template #default>
      <slot>
        <v-radio-group
          :model-value="value"
          @update:model-value="change"
          :disabled="disabled"
          hide-details
          density="compact"
          row
        >
          <v-radio density="compact" label="是" :value="true"></v-radio>
          <v-radio density="compact" label="否" :value="false"></v-radio>
          <v-radio density="compact" label="待定" :value="null"></v-radio>
        </v-radio-group>
      </slot>
    </template>
    <template #prepend>
      <slot name="prepend"></slot>
    </template>
  </v-input>
</template>
 
<script>
export default {
  // functional:true,
  props: {
    value: Boolean,

    disabled: Boolean,
    label: String,
    description: String,
    errorMessages: Array,
    isXs: Boolean,
    multiple: Boolean,
    values: Array,
  },
  methods: {
    change(val) { 
      this.$emit("update:modelValue", val);
      this.$emit("change", val);
      this.$emit("input", val);
    },
  },
};
</script>
 