import h from "../../utils/render";
import { defineAsyncComponent } from 'vue';
/**
 * 地图组件
 */
export const Map = {
  provide() {
    return {
      getMode: () => this.mode
    }
  },
  props: {
    mode: String
  },
  data() {
    return {
      dic: {
        bd: defineAsyncComponent(() => import('./BMap/Map')),
        gg: defineAsyncComponent(() => import('./GMap/Map'))
      }
    };
  },
  render() {
    return h(this.dic[this.mode], {
      props: this.$attrs
    }, this.$slots.default ? this.$slots.default() : []);
  }
};

/**
 * 抽象组件基类,使之适应多厂商地图
 */
const Base = {
  inject: ['getMode'],
  data() {
    return {
      dic: {}
    };
  },
  computed: {
    mode() {
      return this.getMode()
    }
  },
  render() {
    return h(this.dic[this.mode], {
      props: this.$attrs
    }, this.$slots.default ? this.$slots.default() : []);
  }
}

/**
 * 地图控件
 */
export const Control = {
  mixins: [Base],
  data() {
    return {
      dic: {
        bd: defineAsyncComponent(() => import('./BMap/Control')),
        gg: defineAsyncComponent(() => import('./GMap/Control'))
      }
    };
  }
};

/**
 * 标记
 */
export const Mark = {
  mixins: [Base],
  data() {
    return {
      dic: {
        bd: defineAsyncComponent(() => import('./BMap/Mark')),
        gg: defineAsyncComponent(() => import('./GMap/Mark'))
      }
    };
  }
}

/**
 * 信息窗口
 */
export const InfoWindow = {
  mixins: [Base],
  data() {
    return {
      dic: {
        bd: defineAsyncComponent(() => import('./BMap/InfoWindow')),
        gg: defineAsyncComponent(() => import('./GMap/InfoWindow'))
      }
    };
  }
}