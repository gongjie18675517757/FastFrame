<template>
  <v-container fluid ref="container" v-resize="handleResize">
    <v-card flat rounded="0">
      <v-toolbar flat density="compact" height="30px" v-if="!isTab">
        <v-toolbar-title>{{ title }}</v-toolbar-title>
        <v-spacer></v-spacer>
        <v-btn icon @click="$emit('close')" title="关闭" v-if="isDialog">
          <v-icon>close</v-icon>
        </v-btn>
        <v-menu
          offset-y
          v-if="$vuetify.display.smAndDown && visibleToolItems.length > 0"
        >
          <template v-slot:activator="{ props: activatorProps }">
            <v-btn v-bind="activatorProps" icon color="primary" size="small" title="更多">
              <v-icon>more_vert</v-icon>
              <!-- 设置 -->
            </v-btn>
          </template>

          <v-list density="compact">
            <permission-facatory
              v-for="item in [
                ...($vuetify.display.smAndDown ? visibleToolItems : []),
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
              v-if="hasManage && model.Id"
              @click="$emit('toggle:showMamageField')"
            >
              <v-list-item-action>
                <v-checkbox :model-value="showMamageField"></v-checkbox>
              </v-list-item-action>
              
                <v-list-item-title>{{ "显示管理字段" }}</v-list-item-title>
              
            </v-list-item>
          </v-list>
        </v-menu>
      </v-toolbar>
      <!-- <v-divider></v-divider> -->
      <v-card-text
        class="form-content"
        v-if="model"
        :class="[
          isDialog ? 'dialogPage' : isTab ? 'tabPage' : 'fullPage',
          'form-page',
        ]"
      >
        <v-row align="center" justify="center">
          <v-col
            v-for="group in formGroups"
            :key="group.key.title"
            v-bind="pageFlex"
          >
            <v-card
              v-if="group.values.filter((x) => !x.template).length > 0"
              elevation="1"
              :class="{ 'no-box-shadow': formGroups.length == 1 }"
            >
              <v-toolbar flat color="transparent" density="compact" height="30px">
                <v-toolbar-title>{{ group.key.title }}:</v-toolbar-title>
                <v-spacer></v-spacer>
                <v-toolbar-items>
                  <v-btn icon @click="toggleFold(group.key.title)" color="p">
                    <v-icon v-if="isFold(group.key.title)">expand_more</v-icon>
                    <v-icon v-else>expand_less</v-icon>
                  </v-btn>
                </v-toolbar-items>
              </v-toolbar>
              <!-- <v-divider></v-divider> -->
              <v-card-text v-show="!isFold(group.key.title)">
                <v-row align="center" no-gutters>
                  <slot
                    v-for="item in group.values.filter((x) => !x.template)"
                    :name="item.Name"
                  >
                    <v-col :cols="item.cols">
                      <FormInput
                        :key="item.Name"
                        v-bind="item"
                        :model="model"
                        :canEdit="canEdit"
                        :disabled="!canEdit"
                        :errorMessages="formErrorMessages[item.Name]"
                        :value="model[item.Name]"
                        :labelWidth="labelWidth"
                        @change="
                          $emit('changed', { item: item, value: $event })
                        "
                        @input="handleInput(item, $event)"
                        :ref="item.Name"
                      />
                    </v-col>
                  </slot>
                </v-row>
              </v-card-text>
            </v-card>
            <component
              v-else
              v-for="item in group.values.filter((x) => !!x.template)"
              :key="item.Name"
              :is="item.template"
              v-bind="item"
              :model="model"
              :canEdit="canEdit"
              :disabled="!canEdit"
              :singleLine="singleLine"
              :errorMessages="formErrorMessages[item.Name]"
              :value="model[item.Name]"
              :isFold="isFold(group.key.title)"
              @change="$emit('changed', { item: item, value: $event })"
              @input="handleInput(item, $event)"
              :ref="item.Name"
            >
              <template #fold-button>
                <v-toolbar-items>
                  <v-btn icon @click="toggleFold(group.key.title)" color="p">
                    <v-icon v-if="isFold(group.key.title)">expand_more</v-icon>
                    <v-icon v-else>expand_less</v-icon>
                  </v-btn>
                </v-toolbar-items>
              </template>
            </component>
          </v-col>
        </v-row>
      </v-card-text>
      <v-card-actions v-if="!hideToolitem">
        <v-spacer></v-spacer>
        <permission-facatory
          v-for="btn in visibleToolItems.filter(evalVisible)"
          :key="btn.key || btn.name"
          :permission="btn.permission"
        >
          <component
            :is="btn.component || 'v-btn'"
            @click="evalAction(btn)"
            v-bind="buttonProps(btn)"
            :disabled="evalDisabled(btn)"
            :block="$vuetify.display.smAndDown"
          >
            <v-icon start v-if="btn.iconName">{{ btn.iconName }}</v-icon>
            {{ btn.title }}
          </component>
        </permission-facatory>
        <v-spacer></v-spacer>
      </v-card-actions>
    </v-card>
  </v-container>
</template>

<script>
/* eslint-disable vue/no-mutating-props */
import ScrollArea from "@/components/ScrollArea.vue";
import FormInput from "@/components/Inputs";
import { buttonProps } from "@/utils/render";

export default {
  components: {
    FormInput,
    ScrollArea,
  },

  props: {
    isDialog: Boolean,
    isTab: Boolean,
    hideToolitem: Boolean,
    title: String,
    id: String,
    model: Object,
    formErrorMessages: Object,
    options: Array,
    singleLine: Boolean,
    showMamageField: Boolean,
    canEdit: Boolean,
    hasManage: Boolean,
    formGroups: Array,
    toolItems: Array,
    pageFormCols: {
      type: Number,
      default: 1,
    },
    pageFlex: {
      type: Object,
      default: () => ({
        cols: 12,
      }),
    },
  },
  data() {
    return {
      folds: [],
      containerWidth: 0,
    };
  },
  computed: {
    flex() {
      if (!this.singleLine) {
        return {
          xs12: true,
        };
      } else {
        return {
          xs12: true,
        };
      }
    },
    formGroupExpandValue: {
      get() {
        return this.formGroups.map((r) => r.key.value);
      },
      set(val) {
        for (let index = 0; index < val.length; index++) {
          const value = val[index];
          this.formGroups[index].value = value;
        }
      },
    },
    visibleToolItems() {
      if (this.hideToolitem) return [];
      return this.toolItems.filter(this.evalVisible);
    },
    labelWidth() {
      // return this.formGroups.map((v) =>
      //   v.values.map((x) => (x.Description ? x.Description.length : 0))
      // );
      return this.containerWidth > 1220 ? "10em" : "10em";
    },
  },

  methods: {
    buttonProps,
    isFold(key) {
      return this.folds.includes(key);
    },
    toggleFold(key) {
      if (this.isFold(key)) {
        this.folds = this.folds.filter((v) => v != key);
      } else {
        this.folds.push(key);
      }
    },
    handleInput(item, v) {
      this.model[item.Name] = v;
      this.$emit("tooggle:changed");
    },
    evalVisible({ visible }) {
      if (!visible) {
        return true;
      }
      let val = true;
      if (typeof visible == "function") val = visible.call(this, this.model);
      if (typeof visible == "boolean") val = visible;
      if (typeof visible == "string") val = !!visible;

      return val;
    },
    evalDisabled({ disabled }) {
      let val = false;
      if (typeof disabled == "function") val = disabled.call(this, this.model);
      if (typeof disabled == "boolean") val = disabled;
      if (typeof disabled == "string") val = !!disabled;

      return val;
    },
    evalAction(item) {
      item.action && item.action(item);
    },
    handleResize() {
      this.containerWidth = this.$refs.container.clientWidth;
    },
  },
};
</script>

<style scoped lang="stylus">
.subheader {
  padding: 0px;
}

.handIcon {
  cursor: pointer;
}

.fullPage {
  height: calc(100vh - 167px);
  overflow: auto;
  overflow-x: hidden;
}

.tabPage {
  height: calc(100vh - 200px);
  overflow: auto;
  overflow-x: hidden;
}

.dialogPage {
  max-height: calc(100vh - 255px);
  overflow: auto;
  overflow-x: hidden;
}

.singleLine .v-card__text {
  padding: 5px;
}

.container.grid-list-xl .layout.singleLine .flex {
  padding: 5px;
}
</style>
<style lang="stylus">
.form-content.v-card__text {
  padding: 0px;
}

.form-content .v-toolbar__title {
  font-size: 15px;
}
</style>

