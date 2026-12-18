import h, { getAttrs, getListeners } from '../../utils/render'
import { getDownLoadPath } from '../../config'
import {
  getValue,
  setValue,
  upload
} from '../../utils'
export default {
  name: 'file-input',
  props: {
    model: Object,
    value: String,
    disabled: Boolean,
    label: String,
    Name: String,
    errorMessages: Array,
    description: String,
    RelateKeyFieldName: String,
    isXs: Boolean
  },
  render() {
    let file_id = getValue(this.model, this.RelateKeyFieldName)

    return h('v-text-field', {
      props: {
        ...getAttrs(this.$attrs),
        'show-size': false,
        readonly: true,
        'append-icon': this.value ? 'mdi-download' : '',
        value: this.value,
        placeholder: this.description,
        dense: true,
        singleLine: !this.isXs,
        clearable: !this.disabled && !!this.value
      },
      on: {
        ...getListeners(this.$attrs),
        click: () => {
          if (this.disabled)
            return;
          upload().then(([file]) => {
            this.$emit('update:modelValue', file.Name);
            this.$emit('input', file.Name);
            this.$emit('change', file);
            setValue(this.model, this.RelateKeyFieldName, file.Id);
          })
        },
        'click:append': () => {
          window.open(getDownLoadPath(file_id, this.value));
        },
        'click:clear': () => {
          this.$emit('update:modelValue', null);
          this.$emit('input', null);
          this.$emit('change', null);
          setValue(this.model, this.RelateKeyFieldName, null);
        },
      }
    },
      {
        prepend: () => this.$slots.prepend ? this.$slots.prepend() : []
      })
  }
}
