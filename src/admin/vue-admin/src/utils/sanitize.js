import DOMPurify from "dompurify";

/**
 * 富文本/通知内容清洗配置
 * 默认白名单已包含表格、图片、标题、列表等展示用标签；
 * 这里额外禁止 style 标签与内联 style 属性，避免样式穿透页面骨架
 */
const sanitizeConfig = {
  FORBID_TAGS: ["script", "style"],
  FORBID_ATTR: ["style"],
  ADD_ATTR: ["target"],
};

/**
 * 清洗待渲染的HTML，返回可安全用于 v-html / innerHTML 的字符串
 * @param {string} html
 * @returns {string}
 */
export function sanitizeHtml(html) {
  if (html === null || html === undefined || html === "") return "";
  return DOMPurify.sanitize(String(html), sanitizeConfig);
}

export default sanitizeHtml;
