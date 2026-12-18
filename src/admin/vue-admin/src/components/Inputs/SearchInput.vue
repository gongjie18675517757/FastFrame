<script>
import h, { getAttrs, getListeners } from "../../utils/render";
import { setValue } from "../../utils";
import Combobox from "./Combobox.vue";
export default {
  name: 'v-search-input',
  props: {
    model: Object,
    RelateKeyFieldName: String,
    Name: String
  },
  render() {
    const props = { ...getAttrs(this.$attrs), ...this.$props };
    const listeners = getListeners(this.$attrs);
    const { model, RelateKeyFieldName, Name } = props;
    return h(
      Combobox,
      {
        props: {
          ...props,
          itemText: "Value",
          itemValue: "Value",
        },
        on: {
          ...listeners,
          change: (kv) => {
            if (RelateKeyFieldName && model) {
              setValue(model, RelateKeyFieldName, null);
              if (kv && kv.Id) {
                setValue(model, RelateKeyFieldName, kv.Id);
              } else {
                setValue(model, Name, null);
              }
            }

            listeners && listeners.change && listeners.change(kv);
          },
        },
      },
      this.$slots.default ? { default: () => this.$slots.default() } : undefined
    );
  },
};
</script>

<style>
</style>
