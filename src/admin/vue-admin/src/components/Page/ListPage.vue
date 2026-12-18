<template >
  <v-container fluid>
    <v-row>
      <v-col cols="12" :style="{ padding: isTab ? '0px' : null }">
        <v-card rounded="0">
          <v-toolbar flat density="compact" height="30px" color="transparent">
            <template v-if="$store.state.singlePageMode || isDialog">
              <v-toolbar-title>{{ direction }}</v-toolbar-title>
            </template>
            <v-spacer></v-spacer>

            <v-toolbar-items
              class="hidden-sm-and-down btn-group"
              v-if="!hideToolItem"
            >
              <permission-facatory
                v-for="btn in items1"
                :key="btn.key || btn.name"
                :permission="btn.permission"
              >
                <component
                  :is="btn.component || 'v-btn'"
                  @click="evalAction(btn)"
                  :disabled="evalDisabled(btn)"
                  v-bind="buttonProps(btn)"
                  :action="null"
                >
                  <v-icon start v-if="btn.iconName">{{ btn.iconName }}</v-icon>
                  {{ btn.title }}
                </component>
              </permission-facatory>
            </v-toolbar-items>
            <!-- <v-spacer></v-spacer> -->
            <!-- <span> -->
            <v-menu
              offset-y
              :close-on-content-click="false"
              v-if="!hideToolItem"
            >
              <template v-slot:activator="{ props: activatorProps }">
                <v-btn
                  title="更多"
                  size="small"
                  variant="text"
                  v-bind="activatorProps"
                  :color="$vuetify.display.smAndDown ? '' : 'success'"
                  :icon="$vuetify.display.smAndDown"
                >
                  <v-icon>more_vert</v-icon>
                  <span v-if="!$vuetify.display.smAndDown"></span>
                </v-btn>
              </template>
              <v-list density="compact">
                <permission-facatory
                  v-for="item in [
                    ...($vuetify.display.smAndDown ? items : items2),
                  ]"
                  :key="item.key || item.name"
                  :permission="item.permission"
                >
                  <v-list-item
                    :title="item.title"
                    :disabled="evalDisabled(item)"
                    @click="evalAction(item)"
                  >
                    <v-list-item-action>
                      <v-icon>{{ item.iconName }}</v-icon>
                    </v-list-item-action>

                    
                      <v-list-item-title>{{ item.title }}</v-list-item-title>
                    
                  </v-list-item>
                </permission-facatory>

                <v-list-item
                  v-if="this.ModuleStrut.HasManage"
                  @click="$emit('changeShowMamageField')"
                >
                  <v-list-item-action>
                    <v-checkbox :model-value="showMamageField"></v-checkbox>
                  </v-list-item-action>
                  
                    <v-list-item-title>显示管理字段</v-list-item-title>
                    <v-list-item-subtitle
                      >录入人,修改人,录入时间,修改时间</v-list-item-subtitle
                    >
                  
                </v-list-item>
              </v-list>
            </v-menu>
            <v-btn icon @click="$emit('close')" title="关闭" v-if="isDialog">
              <v-icon>close</v-icon>
            </v-btn>
          </v-toolbar>
          <v-divider></v-divider>
          <v-card-text class="pa-0">
            <v-row class="pa-4" justify="space-between">
              <v-col cols="2" style="padding: 0px" v-if="treeComponent">
                <component :is="treeComponent" :height="tableHeight" />
              </v-col>
              <v-divider vertical v-if="treeComponent"></v-divider>
              <v-col
                :cols="treeComponent ? 10 : null"
                class="d-flex text-center"
                style="padding: 0px; padding-left: 5px"
              >
                <v-scroll-y-transition mode="out-in">
                  <DataGrid
                    :items="rows"
                    :totalItems="total"
                    :loading="loading"
                    :columns="columns"
                    rowKey="Id"
                    :value="selection"
                    :hidePager="hidePager"
                    :multiple="!singleSelection"
                    :classArr="tableClassArr"
                    :styleObj="tableStyleObj"
                    :height="tableHeight"
                    :expandComponent="expandComponent"
                    v-on="tableListenter"
                    style="width: 100%"
                  />
                </v-scroll-y-transition>
              </v-col>
            </v-row>
          </v-card-text>
          <v-card-actions v-if="isDialog">
            <v-btn variant="text" @click="$emit('close')">取消</v-btn>
            <v-spacer></v-spacer>
            <v-btn color="primary" variant="text" @click="$emit('success')">确认</v-btn>
          </v-card-actions>
        </v-card>
      </v-col>
    </v-row>
  </v-container>
</template>

<script>
import DataGrid from "@/components/Table/DataTable.vue";
import { skip, take } from "../../utils";
import { getListeners, buttonProps } from "../../utils/render";

export default {
  components: {
    DataGrid,
  },
  props: {
    toolItems: {
      type: Array,
      default: () => [],
    },
    toolSpliceCount: Number,
    direction: String,
    isDialog: Boolean,
    isTab: Boolean,
    tableHeight: String,
    hideToolItem: Boolean,
    columns: {
      type: Array,
      default: () => [],
    },
    rows: {
      type: Array,
      default: () => [],
    },
    selection: {
      type: Array,
      default: () => [],
    },
    loading: Boolean,
    tableClassArr: Array,
    tableStyleObj: Object,
    total: Number,
    singleSelection: Boolean,
    hidePager: Boolean,
    showMamageField: Boolean,
    ModuleStrut: {
      type: Object,
      default: () => ({}),
    },
    expandComponent: [Object, Function],
    treeComponent: [Object, Function],
  },
  computed: {
    context() {
      return {
        selection: this.selection,
        rows: this.rows,
      };
    },
    items() {
      return this.toolItems.filter(this.evalVisible);
    },
    items1() {
      return take(this.items, this.toolSpliceCount);
    },
    items2() {
      return skip(this.items, this.toolSpliceCount);
    },
    tableListenter() {
      return {
        ...getListeners(this.$attrs),
        input: (val) => this.$emit("selection_update", val),
      };
    },
  },
  methods: {
    buttonProps,
    evalVisible({ visible }) {
      if (!visible) {
        return true;
      }
      let val = true;
      if (typeof visible == "function") val = visible.call(this, this.context);
      if (typeof visible == "boolean") val = visible;
      if (typeof visible == "string") val = !!visible;

      return val;
    },
    evalDisabled({ disabled }) {
      let val = false;
      if (typeof disabled == "function")
        val = disabled.call(this, this.context);
      if (typeof disabled == "boolean") val = disabled;
      if (typeof disabled == "string") val = !!disabled;

      return val;
    },
    evalAction(item) {
      this.$emit(`toolItemClick`, item);
    },
  },
  watch: {},
};
</script>

<style scoped lang="stylus">
.btn-group .v-btn {
  // padding: 0px;
  // margin: 1px;
}

.btn-group {
  .v-btn {
    margin: 1px;
    // padding: 1px;
    min-width: 50px;
  }

  button, html [type='button'], [type='reset'], [type='submit'] {
    margin: 1px;
  }
}

.selection {
  background: #eee;
}

.theme--dark.v-table thead th {
  background-color: #424242;
}

.theme--light.v-table thead th {
  background-color: #ffffff;
}
</style>