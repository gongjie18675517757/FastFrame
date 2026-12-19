<script>
import h from "../utils/render";
export default {
  props: {
    tag: {
      type: String,
      default: "script",
    },
    src: {
      type: String,
      required: true,
    },
  },
  render() {
    return h(this.tag, {
      attrs: {
        src: this.src,
      },
      on: {
        load: () => {
          this.$emit("load");
        },
      },
    });
  },
};
</script>