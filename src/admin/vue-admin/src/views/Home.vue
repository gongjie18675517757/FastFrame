<template>
  <v-app>
    <Menus />
    <Toolbar :title="title" />
    <v-main>
      <v-fade-transition mode="out-in">
        <div v-if="$store.state.singlePageMode">
          <router-view v-slot="{ Component }">
            <keep-alive>
              <component :is="Component" v-if="$route.meta.keepAlive && resufreshed" />
            </keep-alive>
            <component :is="Component" v-if="!$route.meta.keepAlive && resufreshed" />
          </router-view>
        </div>
        <Pages v-else />
      </v-fade-transition>
    </v-main>
    <Setting />
    <v-footer app>
      <span>&copy; 2017</span>
    </v-footer>
  </v-app>
</template>

<script>
import Setting from "@/components/Setting.vue";
import Menus from "@/components/Menus.vue";
import Toolbar from "@/components/Toolbar.vue";
import Pages from "./Pages.vue";

export default {
  components: {
    Setting,
    Menus,
    Toolbar,
    Pages
  },
  provide() {
    return {
      reload: this.resufresh
    };
  },
  data() {
    return {
      fixed: false,
      resufreshed: true
    };
  },
  computed: {
    title() {
      return this.$store.state.tenant.FullName;
    },
    singlePageMode() {
      return this.$store.state.singlePageMode;
    }
  },
  created() {
    window.getMatchedComponents=(v)=>this.$router.resolve(v).matched.map(m=>m.components && m.components.default)
  },
  methods: {
    resufresh() {
      this.resufreshed = false;
      this.$nextTick(function() {
        this.resufreshed = true;
      });
    }
  }
};
</script>
<style scoped>
.v-toolbar {
  box-shadow: none;
  -webkit-box-shadow: none;
}
body {
  overflow: hidden;
}
.container {
  padding: 5px;
}
.tabs {
  background: #ffffff;
}
</style>
<style>
</style>


 