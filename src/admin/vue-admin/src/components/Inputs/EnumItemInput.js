import h, { getListeners } from '../../utils/render'
import store from '../../store'
import TreeInput from '../Trees/TreeInput.vue'
export default {
    name: 'enum-item-input',
    props: {
        value: [String, Number, Array],
        disabled: Boolean,
        errorMessages: Array,
        description: String,
        EnumItemInfo: Number,
        multiple: Boolean
    },
    render() {
        const props = this.$props;
        const listeners = getListeners(this.$attrs);
        return h(TreeInput, {
            props: {
                disabled: props.disabled,
                multiple: props.multiple,
                errorMessages: props.errorMessages,
                description: props.description,
                value: store.getters.getItemValues(props.EnumItemInfo)[props.value],
                requestUrl: "/api/EnumItem/TreeList",
                init_super_key: String(props.EnumItemInfo)
            },
            on: {
                input: ev => {
                    listeners.input && listeners.input(ev.IntKey)
                    listeners.change && listeners.change(ev)
                }
            }
        }, this.$slots.default ? { default: () => this.$slots.default() } : undefined)
    }
}
