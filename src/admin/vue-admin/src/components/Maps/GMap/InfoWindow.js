import h from "../../../utils/render";
import Mark from "./Mark";
import {
  Base
} from "../mapUtils";
export default {
  mixins: [Base],
  components: {
    Mark
  },
  props: {
    lng: Number,
    lat: Number
  },
  render() {
    return h('div', null, [
      this.$slots.default ? this.$slots.default() : [],
      h(Mark, {
        props: {
          lng: this.lng,
          lat: this.lat
        },
        on: {
          click: this.handleClick
        },
        ref: 'mark',
      })
    ])
  },
  methods: {
    load() {
      this.instance = new window.google.maps.InfoWindow({
        content: this.$el,
      });

    },
    handleClick() {
      this.instance.open(this.map,this.$refs.mark.instance)
    }
  }
};