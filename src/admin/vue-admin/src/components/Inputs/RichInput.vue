<template>
  <v-col cols="12" style="padding: 0 0 5px 0">
    <v-card rounded="0">
      <v-toolbar flat density="compact" color="transparent" height="30px;">
        <v-toolbar-title>{{ title }}:</v-toolbar-title>
        <v-messages color="error" :messages="errorMessages"></v-messages>
      </v-toolbar>
      <v-card-text>
        <RemoteJS src="/libs/wangEditor.min.js" @load="onLoad" />
        <div v-if="!canEdit" v-html="sanitize(content)" class="w-e-text"></div>
        <div v-else ref="editor"></div>
      </v-card-text>
    </v-card>
  </v-col>
</template>


<script>
import { getDownLoadPath } from "../../config";
import { postFiles } from "../../utils";
import { sanitizeHtml } from "../../utils/sanitize";
import RemoteJS from "../RemoteJS.vue";
export default {
  components: { RemoteJS },
  props: {
    value: String,
    canEdit: Boolean,
    title: String,
    errorMessages: Array,
  },
  editor: null,
  data() {
    return {
      isLoad: false,
    };
  },
  computed: {
    content: {
      get() {
        return this.value;
      },
      set(val) {
        this.$emit("input", val);
        this.$emit("change", val);
      },
    },
  },

  watch: {
    canEdit() {
      this.$nextTick(this.init);
    },
  },
  mounted() {
    this.init();
  },
  beforeUnmount() {
    // 调用销毁 API 对当前编辑器实例进行销毁
    if (this.editor && this.editor.destroy) this.editor.destroy();
    this.editor = null;
  },
  methods: {
    sanitize(html) {
      return sanitizeHtml(html);
    },
    onLoad() {
      this.isLoad = true;
      this.init();
    },
    init() {
      if (this.canEdit && this.isLoad) {
        var E = window.wangEditor;
        var editor = new E(this.$refs.editor);
        editor.customConfig.onchange = (html) => {
          this.content = html;
        };
        // editor.customConfig.uploadImgShowBase64 = true; // 使用 base64 保存图片
        editor.customConfig.customUploadImg = this.handleFileUpload;
        editor.customConfig.customUploadVideo = this.handleFileUpload;
        editor.create();
        editor.txt.html(this.content);

        this.editor = editor;
      }
    },
    handleFileUpload(resultFiles, insertImgFn) {
      postFiles(resultFiles).then((arr) => {
        for (const f of arr) {
          insertImgFn(getDownLoadPath(f.Id, f.Name));
        }
      });
    },
  },
};
</script>

<style>
/* .rich-input {
    height: 200px;
  } */
</style>