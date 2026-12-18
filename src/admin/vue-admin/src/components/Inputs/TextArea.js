import h, { getAttrs, getListeners } from '../../utils/render'
export default {
  props: {
    value: String,
    disabled: Boolean,
    label: String,
    description: String,
    errorMessages: Array,
    isXs: Boolean
  },
  render() {

    return h('v-textarea', {
      props: {
        ...getAttrs(this.$attrs),
        value: this.value,
        disabled: this.disabled,
        label: this.label,
        placeholder: this.description,
        errorMessages: this.errorMessages,
        rows: 1,
        'auto-grow': true,
        dense: true,
        singleLine: !this.isXs,
      },
      on: {
        ...getListeners(this.$attrs),
        input: (val) => {
          this.$emit('update:modelValue', val);
          this.$emit('input', val);
        },
        change: val => this.$emit('change', val)
      }
    }, {
      prepend: () => this.$slots.prepend ? this.$slots.prepend() : []
    })
  }
}
