import h from "../../../utils/render";
import {
  Base
} from "../mapUtils";
export default {
  mixins: [Base],
  props: {
    lat: Number,
    lng: Number,
    title: String
  },
  render() {
    return h('div', {}, this.$slots.default ? this.$slots.default() : [])
  },
  beforeUnmount() {
    if (this.map && this.instance) {
      this.map.removeOverlay(this.instance);
      this.instance.removeEventListener("click", this.emitClick);
    }
  },
  watch: {
    lat(val) {
      this.instance.setPosition(new window.BMap.Point(this.lng, val));
    },
    lng(val) {
      this.instance.setPosition(new window.BMap.Point(val, this.lat));
    },
    title(val) {
      this.instance.setTitle(val);
    }
  },
  methods: {
    load() {
      this.instance = new window.BMap.Marker(new window.BMap.Point(this.lng, this.lat), {
        title: this.title
      });
      this.map.addOverlay(this.instance);
      this.instance.addEventListener("click", this.emitClick);
    },
    emitClick(e) {
      this.$emit("click", e);
    }
  }
};