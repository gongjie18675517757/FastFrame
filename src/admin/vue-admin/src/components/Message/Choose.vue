<template>
  <v-card>
    <v-toolbar flat density="compact" color="transparent">
      <v-toolbar-title>{{ title }}</v-toolbar-title>
      <v-spacer></v-spacer>
    </v-toolbar>

    <v-card-text>
      <p v-if="text">{{ text }}</p>
      <template v-if="multiple">
        <v-checkbox
          v-for="n in values"
          :key="n.Key || n"
          :label="n.Value || n"
          :model-value="value.includes(n.Key || n)"
          @update:model-value="toggle(n, $event)"
          hide-details
        ></v-checkbox>
      </template>
      <template v-else>
        <v-radio-group v-model="value" hide-details="">
          <v-radio
            v-for="n in values"
            :key="n.Key || n"
            :label="n.Value || n"
            :value="n.Key || n"
          ></v-radio>
        </v-radio-group>
      </template>
    </v-card-text>
    <v-card-actions>
      <v-btn variant="text" @click="cancel">取消</v-btn>
      <v-spacer></v-spacer>
      <v-btn
        color="primary"
        variant="text"
        @click="success"
        :disabled="!value || value.length == 0"
        >确认
        <template v-if="timeoute">({{ val }})</template>
      </v-btn>
    </v-card-actions>
  </v-card>
</template>

<script>
export default {
  props: {
    title: String,
    text: String,
    values: Array,
    timeoute: Number,
    multiple: Boolean
  },
  data() {
    return {
      val: this.timeoute,
      value: this.multiple ? [] : null
    };
  },
  mounted() {
    if (this.timeoute) {
      this.interval = setInterval(() => {
        this.val -= 1;
        if (this.val <= 0) {
          this.cancel();
        }
      }, 1000);
    }
  },
  beforeUnmount() {
    if (this.interval) {
      clearInterval(this.interval);
      this.interval = null;
    }
  },
  methods: {
    cancel() {
      this.$emit("close");
    },
    success() {
      this.$emit("success", this.value);
    },
    toggle(n, checked) {
      const val = n.Key || n;
      if (checked) {
        this.value.push(val);
      } else {
        this.value = this.value.filter(v => v != val);
      }
    }
  }
};
</script>

 