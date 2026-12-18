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
      this.map.removeControl(this.instance);
    }
  },
  methods: {
    load() {
      function control() {
        this.defaultAnchor = window.BMAP_ANCHOR_TOP_LEFT;
        this.defaultOffset = new window.BMap.Size(0, 0);
      }
      control.prototype = new window.BMap.Control();
      control.prototype.initialize = map =>
        map.getContainer().appendChild(this.$el);
      this.instance = new control();
      this.map.addControl(this.instance);
    }
  }
};