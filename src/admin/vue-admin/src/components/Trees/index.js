import BaseTree from './BaseTree.vue'
import h, { getAttrs, getListeners } from '../../utils/render'
export function makeTree({ requestUrl, type_name }) {
    return {
        inheritAttrs: true,
        render() {
            const props = this.$props;
            const children = this.$slots.default ? this.$slots.default() : null;
            return h(BaseTree, {
                on: getListeners(this.$attrs),
                props: {
                    ...props,
                    ...getAttrs(this.$attrs),
                    requestUrl: requestUrl || type_name ? `/api/${type_name}/TreeList` : null
                }
            }, children)
        }
    }
}