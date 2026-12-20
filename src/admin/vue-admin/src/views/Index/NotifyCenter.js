import h from "@/utils/render";
import { sanitizeHtml } from "@/utils/sanitize";

let pageInfo = {
  area: "Basis",
  name: "Notify",
  direction: "通知中心"
};

let dialog = {
  props: ['content'],
  render() {
    let c = h('div', {
      domProps: {
        innerHTML: sanitizeHtml(this.content)
      }
    })

    return h('v-container', {
      props: {
        fluid: true
      }
    }, [h('v-row', {
      props: {
        'align-center': true,
        'justify-center': true,

      }
    }, [h('v-col', {
      props: {
        cols: 12,
      }
    }, [h('v-card', null, [h('v-card-text', null, [c])])])])])
  }
}

import Page from "@/components/Page/ListPageCore.js";

export default {
  ...Page,
  data() {
    return {
      ...Page.data.call(this),
      ...pageInfo
    };
  },
  methods: {
    ...Page.methods,
    getRequestUrl() {
      return '/api/notify/AllList'
    },
    toEdit(model) {
      this.$message.dialog(dialog, {
        content: model.Content
      })
    }
  }
};
