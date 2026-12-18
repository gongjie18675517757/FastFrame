import h from "../../../utils/render";
import {
  Base
} from "../mapUtils";
export default {
  mixins: [Base],
  props: {},
  render() {
    return h('div', {}, this.$slots.default ? this.$slots.default() : [])
  },
  data() {
    return {
      instance: null
    };
  },
  beforeUnmount() {
    if (this.map && this.instance) {
      this.map.controls[window.google.maps.ControlPosition.TOP_LEFT].remove(this.$el);
    }
  },
  methods: {
    load() {
      this.map.controls[window.google.maps.ControlPosition.TOP_LEFT].push(this.$el);
    }
  }
};