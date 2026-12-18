<template>
  <div class="v-text-field">
    <v-input density="compact" :disabled="disabled" @click="handleInputClick">
      <template #default>
        <input type="text" :value="text" readonly :placeholder="description">
      </template>
      <template #prepend>
        <slot name="prepend"></slot>
      </template>
    </v-input>
    <v-menu
      :close-on-content-click="false"
      :disabled="disabled" 
      v-model="menuVisible"
      :target="[x, y]"
    >
      <DatePicker :model-value="currentValue" @update:model-value="handleInput"/>
    </v-menu>
  </div>
</template>

<script>
import { DatePicker } from "v-calendar";
import "v-calendar/style.css";

export default {
  name:'v-date-input',
  components: {
    DatePicker,
  },
  props: {
    value: String,
    modelValue: String,
    disabled: Boolean,
    label: String,
    description: String,
    errorMessages: Array,
    isXs: Boolean,
    type: {
      type: String,
      default: "date",
    },
  },
  data() {
    return {
      x: 0,
      y: 0,
      menuVisible:false
    };
  },
  computed: {
    currentValue() {
      return this.modelValue !== undefined ? this.modelValue : this.value;
    },
    dateValue() {
      if (!this.currentValue) {
        return null;
      } else {
        return this.currentValue.substring(0, 10);
      }
    },
    timeValue() {
      if (!this.currentValue || this.type != "datetime") {
        return null;
      } else {
        return this.currentValue.substring(11, 16);
      }
    },
    text() {
      if (this.currentValue && this.type == "datetime")
        return `${this.dateValue || ""} ${this.timeValue || ""}`;
      else if (this.currentValue) return this.dateValue;
      else return null;
    },
  },
  methods: {
    handleInputClick(e) {
      if (this.disabled) {
        return;
      }
      this.x = e.clientX;
      this.y = e.clientY;
      this.menuVisible = true;
    },
    handleInput(v){
      if (!v) {
        return;
      }
      const date = v instanceof Date ? v : new Date(v);
      const pad = n => `${n}`.padStart(2, "0");
      const dateText = `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
      const val = this.type == "datetime"
        ? `${dateText} ${pad(date.getHours())}:${pad(date.getMinutes())}`
        : dateText;

      this.$emit("update:modelValue", val);
      this.$emit("input", val);
      this.$emit("change", val);
      this.menuVisible = false;
    }
  },
};
</script>
