<template>
  <v-container fluid>
    <v-row align-center justify-center>
      <v-col cols="12" md="8">
        <v-card>
          <v-toolbar flat density="compact" color="transparent">
            <v-toolbar-title>{{ title }}</v-toolbar-title>
            <v-spacer></v-spacer>

            <v-btn icon @click="cancel" title="关闭">
              <v-icon>close</v-icon>
            </v-btn>
          </v-toolbar>
          <v-divider></v-divider>

          <v-card-text  style="min-width: 600px; padding: 0px">
            <ScrollArea class="query-dialog-page">
              <SearchQueryFilterCollection
                :makeOptionsFunc="makeOptionsFunc"
                :value="query_arr"
              />
            </ScrollArea>
          </v-card-text>

          <v-card-actions>
            <v-btn @click="reset" variant="text"> 重置 </v-btn>

            <v-spacer></v-spacer>
            <v-btn color="primary" @click="success">查询</v-btn>
          </v-card-actions>
        </v-card>
      </v-col>
    </v-row>
  </v-container>
</template>

<script>
import ScrollArea from "@/components/ScrollArea.vue";
import SearchQueryFilterCollection from "./SearchQueryFilterCollection.vue";
export default {
  components: { SearchQueryFilterCollection, ScrollArea },
  props: {
    title: String,
    value: Array,
    makeOptionsFunc: Function,
  },
  data() {
    return {
      conds: {
        and: "且",
        or: "或",
      },
      query_arr: this.value,
    };
  },
  mounted() {},
  methods: {
    success() {
      this.$emit("success", this.query_arr);
    },
    cancel() {
      this.$emit("close");
    },
    reset() {
      this.query_arr = this.makeOptionsFunc();
    },
  },
};
</script>

 

<style lang="stylus">
.query-dialog-page {
  height: calc(100vh - 265px);
  overflow: auto;
  padding: 12px;
  min-width: 500px;

  .v-text-field__details,.v-messages {
    display: none;
  }
}
</style>
