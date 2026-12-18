<template>
  <v-list-group :prepend-icon="icon"  no-action :sub-group="level>1">
     
    <template v-slot:activator>
      
        <v-list-item-title>{{ title }}</v-list-item-title>
      
    </template>

    <template v-for="(subItem, i) in items">
      <VSelf
        v-if="subItem.items && subItem.items.length>0"
        :key="subItem.name"
        v-bind="subItem"
        :level="level+1"
      />
      <v-list-item v-else :key="i" :to="subItem.path" :disabled="subItem.disabled" ripple="ripple">
        <v-list-item-title>{{ subItem.title }}</v-list-item-title>
        <v-list-item-action v-if="subItem.icon">
          <v-icon>{{ subItem.icon }}</v-icon>
        </v-list-item-action>
      </v-list-item>
    </template>
  </v-list-group>
</template>

<script>
import { defineAsyncComponent } from "vue";
export default {
  components: {
    VSelf: defineAsyncComponent(() => import("./MenuGroup.vue"))
  },
  props: {
    icon: String,
    title: String,
    items: Array,
    level: Number
  }
};
</script>

 
