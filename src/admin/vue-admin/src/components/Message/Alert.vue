<template>
  <v-row align-center justify-center>
    <v-col cols="12">
      <v-card rounded="0">
        <v-toolbar flat density="compact">
          <v-toolbar-title>{{ title }}</v-toolbar-title>
          <v-spacer></v-spacer>
        </v-toolbar>
        <v-divider></v-divider>
        <v-card-text>
          <component v-if="content && content.render" :is="content"/>
          <div v-else v-html="sanitize(content)"></div>
          <v-divider class="mt-5"></v-divider>
        </v-card-text>
        <v-card-actions>
          <v-spacer></v-spacer>
          <v-btn color="primary" variant="text" @click="success"
            >确认
            <template v-if="timeout"> ({{ timeValue }}) </template>
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-col>
  </v-row>
</template>

<script>
import { sanitizeHtml } from "@/utils/sanitize";

export default {
  props: {
    title: String,
    content: [String, Object],
    color: {
      type: String,
      default: "info",
    },
    timeout: {
      type: Number,
      default: 6 * 1000,
    },
  },
  data() {
    return {
      timeValue: parseInt(this.timeout / 1000),
    };
  },
  mounted() {
    if (this.timeout) {
      this.interval = setInterval(() => {
        this.timeValue -= 1;
        if (this.timeValue <= 0) {
          this.interval = null;
          clearInterval(this.interval);
          this.success();
        }
      }, 1 * 1000);
    }
  },
  beforeUnmount() {
    if (this.interval != null) {
      clearInterval(this.interval);
    }
  },
  methods: {
    sanitize(html) {
      return sanitizeHtml(html);
    },
    success() {
      this.$emit("success");
    },
  },
};
</script>

 