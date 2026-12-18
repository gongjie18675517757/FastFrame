import { h as createVNode, resolveComponent, isVNode } from 'vue'

/**
 * Vue 2 render 数据对象中的关键字
 */
const VUE2_DATA_KEYS = [
  'props', 'attrs', 'on', 'nativeOn', 'domProps', 'scopedSlots',
  'slot', 'staticClass', 'staticStyle', 'model', 'directives'
]

/**
 * Vue 2 与 Vue 3/4 受控属性不同的组件
 */
const MODEL_COMPONENTS = new Set([
  'v-text-field', 'v-textarea', 'v-select', 'v-autocomplete', 'v-combobox',
  'v-checkbox', 'v-switch', 'v-slider', 'v-range-slider', 'v-file-input',
  'v-input', 'v-radio-group', 'v-tabs', 'v-window', 'v-tabs-window',
  'v-overlay', 'v-dialog', 'v-menu', 'v-btn-toggle', 'v-data-table',
  'v-data-table-server', 'v-data-iterator', 'v-progress-linear',
  'v-progress-circular', 'v-color-picker', 'v-chip-group', 'v-item-group',
  'v-expansion-panels', 'v-date-picker', 'v-time-picker', 'v-number-input',
  'v-otp-input', 'v-rating', 'v-treeview', 'v-carousel', 'v-bottom-sheet',
  'v-snackbar', 'v-navigation-drawer', 'v-tooltip', 'v-stepper', 'v-slide-group'
])

/**
 * Vuetify 2 已废弃的外观属性到 3/4 版本的映射
 */
const VARIANT_TAGS = new Set(['v-btn', 'v-chip', 'v-list-item', 'v-card'])

/**
 * 判断是否为 Vue 2 格式的 render 数据
 * @param {*} data 
 */
function isVue2Data(data) {
  return !!data && typeof data === 'object' && VUE2_DATA_KEYS.some(k => k in data)
}

/**
 * 事件名转 Vue 3 监听属性名
 * @param {String} name 
 */
function toListenerKey(name) {
  return `on${name.charAt(0).toUpperCase()}${name.slice(1)}`
}

/**
 * 转换 Vue 2 render 数据对象为 Vue 3 props
 * @param {Object} data 
 */
function toProps(data) {
  const props = {
    ...(data.props || {}),
    ...(data.attrs || {}),
    ...(data.domProps || {})
  }

  if (data.class || data.staticClass) {
    props.class = [data.staticClass, data.class].filter(Boolean)
  }
  if (data.style || data.staticStyle) {
    props.style = [data.staticStyle, data.style].filter(Boolean)
  }
  if (data.key !== undefined) props.key = data.key
  if (data.ref !== undefined) props.ref = data.ref

  const events = { ...(data.nativeOn || {}), ...(data.on || {}) }
  for (const eventName of Object.keys(events)) {
    props[toListenerKey(eventName)] = events[eventName]
  }

  if (data.model) {
    props.modelValue = data.model.value
    props['onUpdate:modelValue'] = data.model.callback
  }

  return props
}

/**
 * 把 Vue 2 的受控属性与事件改写为 Vue 3/4 的写法
 * @param {String} tag 
 * @param {Object} props 
 */
function normalizeModel(tag, props) {
  if (!MODEL_COMPONENTS.has(tag)) return

  if ('value' in props) {
    const value = props.value
    delete props.value
    if (!('modelValue' in props)) {
      props.modelValue = value
    }
  }

  if (props.onInput) {
    const handler = props.onInput
    delete props.onInput
    if (!props['onUpdate:modelValue']) {
      props['onUpdate:modelValue'] = handler
    }
  }
}

/**
 * 兼容 Vuetify 2 的外观属性
 * @param {String} tag 
 * @param {Object} props 
 */
function normalizeVariant(tag, props) {
  if (VARIANT_TAGS.has(tag)) {
    if (props.text === true && !props.variant) props.variant = 'text'
    if (props.outlined === true && !props.variant) props.variant = 'outlined'
    if (props.plain === true && !props.variant) props.variant = 'plain'
  }

  if (props['item-text'] !== undefined && props.itemTitle === undefined) {
    props.itemTitle = props['item-text']
    delete props['item-text']
  }
  if (props.small === true && !props.size) props.size = 'small'
  if (props['x-small'] === true && !props.size) props.size = 'x-small'
  if (props.large === true && !props.size) props.size = 'large'
  if (props.dense === true && !props.density) props.density = 'compact'
}

/**
 * 兼容 Vue 2 的 scopedSlots / children
 * @param {Object} data 
 * @param {*} children 
 */
function toSlots(data, children) {
  const scopedSlots = data && data.scopedSlots
  if (!scopedSlots) return undefined

  const slots = { ...scopedSlots }
  if (children && !slots.default) {
    slots.default = () => (Array.isArray(children) ? children : [children])
  }
  return slots
}

/**
 * 兼容 Vue 2 render 写法的 h 函数
 * 支持字符串组件名（v-xxx）、Vue 2 render 数据对象与 scopedSlots
 */
export function h(tag, data, children) {
  let type = tag
  if (typeof tag === 'string' && tag.startsWith('v-')) {
    type = resolveComponent(tag)
  }

  if (isVue2Data(data)) {
    const props = toProps(data)
    if (typeof tag === 'string') {
      normalizeModel(tag, props)
      normalizeVariant(tag, props)
    }

    const slots = toSlots(data, children)
    return createVNode(type, props, slots || children)
  }

  const props = data ? { ...data } : null
  if (props && typeof tag === 'string') {
    normalizeModel(tag, props)
    normalizeVariant(tag, props)
  }

  return createVNode(type, props, children)
}

/**
 * 转换工具按钮的描述对象为 Vuetify 4 的按钮属性
 * @param {Object} btn
 */
export function buttonProps(btn = {}) {
  const props = { ...btn }
  if (props.text === true && !props.variant) props.variant = 'text'
  if (props.outlined === true && !props.variant) props.variant = 'outlined'
  if (props.plain === true && !props.variant) props.variant = 'plain'
  if (props.small === true && !props.size) props.size = 'small'
  if (props['x-small'] === true && !props.size) props.size = 'x-small'
  if (props.large === true && !props.size) props.size = 'large'
  if (props.dense === true && !props.density) props.density = 'compact'
  if (props.tile === true && !props.rounded) props.rounded = '0'

  for (const key of ['text', 'outlined', 'plain', 'small', 'x-small', 'large', 'dense', 'tile',
    'action', 'permission', 'visible', 'component', 'iconName', 'name', 'key']) {
    delete props[key]
  }
  return props
}

/**
 * 从 $attrs 中提取事件监听（等价于 Vue 2 的 $listeners）
 * @param {Object} attrs 
 */
export function getListeners(attrs = {}) {
  const listeners = {}
  for (const key of Object.keys(attrs)) {
    if (key.startsWith('on') && typeof attrs[key] === 'function') {
      const name = key.slice(2)
      listeners[`${name.charAt(0).toLowerCase()}${name.slice(1)}`] = attrs[key]
    }
  }
  return listeners
}

/**
 * 从 $attrs 中剔除非属性内容（事件、class、style）
 * @param {Object} attrs 
 */
export function getAttrs(attrs = {}) {
  const result = {}
  for (const key of Object.keys(attrs)) {
    if (key.startsWith('on') || key === 'class' || key === 'style') continue
    result[key] = attrs[key]
  }
  return result
}

/**
 * 拼接多个子节点（过滤空值）
 * @param  {...any} children 
 */
export function children(...items) {
  return items.filter(v => v !== null && v !== undefined && v !== false)
}

/**
 * 包装渲染函数，使 h 参数指向兼容实现
 * @param {Function} renderFunc 
 */
export function wrapRender(renderFunc) {
  return function compatRender() {
    return renderFunc.call(this, h)
  }
}

export { isVNode }
export default h
