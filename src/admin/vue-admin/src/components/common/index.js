import store from '../../store'

/**
 * 处理权限，有权限时才会渲染
 */
const PermissionFacatory = {
    name: 'permission-facatory',
    props: {
        permission: {
            type: [String, Array],
            default: null
        }
    },
    render() {
        let { permission } = this;
        const children = this.$slots.default ? this.$slots.default() : null;

        if (!permission || permission.length == 0)
            return children;

        if (!Array.isArray(permission))
            permission = [permission]

        const has_permission = store.getters.existsPermission(permission)
        if (has_permission) {
            return children;
        }

        return null;
    }
}

/**
 * 用于创建一个虚拟组件，绕开VUE只能创建一个根元素
 */
const FragmentsFacatory = {
    name: 'fragments-facatory',
    render() {
        return this.$slots.default ? this.$slots.default() : null;
    }
}

/**
 * 截取字符串
 * @param {*} v
 * @param {*} len
 */
export function substring(v, len) {
    if (!v) {
        return null;
    }

    if (v.length > len) {
        return `${v.substring(0, len)}...`
    }

    return v;
}

export default {
    install(app) {
        app.component('permission-facatory', PermissionFacatory);
        app.component('fragments-facatory', FragmentsFacatory);
        app.config.globalProperties.$substring = substring;
    }
}
