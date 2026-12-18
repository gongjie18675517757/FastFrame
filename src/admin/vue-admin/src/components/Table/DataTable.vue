<template>
  <v-data-table-server
    :fixed-header="!!height"
    :height="height"
    :headers="headers"
    :loading="loading"
    :items="rows"
    :items-length="totalItems || 0"
    :hide-default-footer="hidePager || isXs"
    v-model="selected"
    :item-value="rowKey"
    v-model:items-per-page="itemsPerPage"
    v-model:page="page"
    :items-per-page-options="pager['items-per-page-options']"
    :show-first-last-page="pager.showFirstLastPage"
    :class="[...classArr]"
    :style="styleObj"
    :show-select="!isXs && multiple"
    :show-expand="!!expandComponent"
    density="compact"
    v-on="listeners"
  >
    <template v-slot:[`item.index`]="{ item }">{{ item.index }}</template>
    <template
      v-for="col in columns"
      v-slot:[`item.${col.Name}`]="props"
    >
      <component
        v-if="col.component"
        :key="col.Name"
        :is="col.component"
        :info="col"
        :props="props"
        v-on="listeners"
      />
      <Cell v-else :key="`${col.Name}_x`" :info="col" :model="props.item" :props="props" v-on="listeners" />
    </template>
    <template #no-data>没有加载数据</template>
    <template v-if="!!expandComponent" v-slot:expanded-row="{ item }">
      <tr>
        <td :colspan="headers.length">
          <component :is="expandComponent" :model="item" />
        </td>
      </tr>
    </template>
    <template v-if="!hidePager && isXs" v-slot:[`body.append`]="{ page, pageCount }">
      <tr>
        <td :colspan="headers.length">
          <v-divider />
          <v-btn
            v-if="pageCount > page"
            variant="text"
            color="primary"
            block
            @click="$emit('loadMoreList', { page, itemsPerPage })"
          >下一页</v-btn>
          <p v-else style="height:50px;line-height:50px;text-align: center;color: #dababa;">数据已全部加载完成</p>
        </td>
      </tr>
    </template>
  </v-data-table-server>
</template>

<script>
import Cell from "./Cell";
import { getListeners } from "../../utils/render";
export default {
  components: {
    Cell
  },
  props: {
    value: {
      type: Array,
      default: function() {
        return [];
      }
    },
    rowKey: {
      type: String,
      default: "Id"
    },
    columns: {
      type: Array,
      default: function() {
        return [];
      }
    },
    items: {
      type: Array,
      default: function() {
        return [];
      }
    },
    height: String,
    totalItems: Number,
    multiple: Boolean,
    hidePager: {
      type: Boolean,
      default: true
    },
    loading: Boolean,
    classArr: {
      type: Array,
      default: () => []
    },
    styleObj: Object,
    expandComponent: [Object, Function]
  },
  data() {
    return {
      itemsPerPage: 20,
      page: 1,
      pager: {
        showFirstLastPage: true,
        "items-per-page-options": [10, 15, 20, 30, 50]
      }
    };
  },
  computed: {
    isXs() {
      return this.$vuetify.display.xs;
    },
    selected: {
      get() {
        return this.value;
      },
      set(val) {
        this.$emit("input", val);
      }
    },
    headers() {
      return [
        ...(this.expandComponent
          ? [{ title: "", key: "data-table-expand", width: "20px" }]
          : []),
        ...(this.isXs
          ? []
          : [
              {
                title: "#",
                key: "index",
                sortable: false,
                width: "20px"
              }
            ]),

        ...this.columns.map(c => {
          return {
            title: c.Description,
            key: c.Name,
            sortable: this.isXs ? false : !!c.sortBy,
            width: c.width || "140px",
            align: c.align || "center"
          };
        })
      ];
    },
    rows() {
      return this.items.map((v, i) => ({
        ...v,
        index: i + 1 + (this.page - 1) * this.itemsPerPage
      }));
    },
    listeners() {
      return {
        ...getListeners(this.$attrs),
        toEdit: val => {
          this.$emit("toEdit", val);
        },
        input: val => this.$emit("input", val),
        "update:options": val => {
          const options = {
            ...val,
            sortBy: (val.sortBy || []).map(v => v.key),
            sortDesc: (val.sortBy || []).map(v => v.order === "desc")
          };
          this.$emit("loadList", options);
          this.page = val.page;
        },
        "click:row": (event, { item }) => {
          this.$emit("click:row", item);
          const selected = [...this.value];
          let index = selected.findIndex(v => v == item);
          if (index > -1) {
            selected.splice(index, 1);
          } else {
            if (!this.multiple) {
              selected.splice(0, selected.length);
            }
            selected.push(item);
          }
          this.$emit("input", selected);
        }
      };
    }
  },
  methods: {
    handleRowClick(props) {
      if (!this.multiple) {
        this.currentRow = props.item;
        this.$emit("input", [props.item]);
      } else {
        props.selected = !props.selected;
      }
    }
  }
};
</script>


<style>
.v-data-footer__select .v-select {
  margin: 0;
}
.v-data-footer__select
  .v-text-field
  > .v-input__control
  > .v-input__slot:before {
  border-style: none;
}

.v-data-table-header-mobile {
  display: none;
}

.v-data-table th {
  font-size: 12px;
  padding: 0 5px;
}
.v-data-table td {
  font-size: 12px;
  padding: 0 5px;
}
</style>
