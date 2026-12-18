<template>
  <v-autocomplete
    :loading="loading"
    :items="allItems"
    v-model:search="search"
    :filter="() => true"
    :model-value="value"
    :clearable="!disabled"
    :label="label"
    :disabled="disabled"
    :error-messages="errorMessages"
    :placeholder="description"
    multiple
    density="compact"
    @update:model-value="change"
    item-value="Id"
    item-title="Value"
    return-object
  >
    <template #append-item v-if="!finish">
      <v-lazy>
        <v-list-item @click="moreLoad">
          <v-list-item-title>更多</v-list-item-title>
        </v-list-item>
      </v-lazy>
    </template>
    <template #default>
      <slot></slot>
    </template>
    <template #prepend>
      <slot name="prepend"></slot>
    </template>
  </v-autocomplete>
</template>

<script>
import { debounce, distinct } from "../../utils";
export default {
  props: {
    model: Object,
    value: [Array],
    disabled: Boolean,
    label: String,
    Name: String,
    errorMessages: Array,
    Relate: {
      type: String,
      required: true,
    },
    isXs: Boolean,
    description: String,
    requestUrl: [String, Function],
  },
  data() {
    return {
      loading: false,
      items: [],
      search: "",
      pageIndex: 1,
      finish: false,
    };
  },
  computed: {
    text() {
      return this.value.map(this.Value).join(",");
    },
    allItems() {
      return distinct(
        [...this.value, ...this.items],
        (v) => v.Id,
        (v) => v
      );
    },
  },
  created() {
    this.querySelections = debounce(this.querySelections, 500).bind(this);
  },
  async mounted() {
    if (!this.disabled) this.querySelections("");
  },
  watch: {
    disabled(v) {
      if (!v) {
        this.querySelections(v);
      }
    },
    search(v) {
      this.pageIndex = 1;
      this.finish = false;
      this.querySelections(v);
    },
  },
  methods: {
    async querySelections(v = "") {
      this.loading = true;
      let url = this.requestUrl;
      if (typeof this.requestUrl == "function")
        url = this.requestUrl.call(this, this.model);

      try {
        let res = await this.$http.get(
          `${url}?kw=${v || ""}&page_index=${this.pageIndex}`
        );
        if (this.pageIndex == 1) this.items = res;
        else this.items.push(...res);

        if (res.length > 0) {
          this.pageIndex++;
        } else {
          this.finish = true;
        }
        this.loading = false;
      } catch (error) {
        window.console.error(error);
      }
    },
    change($event = []) {
      this.$emit("update:modelValue", $event);
      this.$emit("change", $event);
      this.$emit("input", $event);
    },
    moreLoad() {
      this.querySelections(this.search);
    },
  },
};
</script>

 