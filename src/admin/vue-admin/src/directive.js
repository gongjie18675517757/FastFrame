import Vue from "vue";

// longpress.directive.js
(function () {
  const removeEndListeners = (el) => {
    el._longpressEvents.end.forEach(([event, listener]) => {
      el.removeEventListener(event, listener);
    });
  };
  const Longpress = {
    // 添加配置参数类型校验
    bind(el, { value: handler, arg: interval = 200, modifiers }) {
        console.log(handler);
      if (typeof handler !== "function") {
        throw new Error("v-longpress 必须绑定函数");
      }

      // 配置参数
      const config = {
        interval: parseInt(interval) || 200,
        shouldStart: (e) => !modifiers.right || e.button === 2, // 支持右键修饰符
        disableScroll: !!modifiers.noscroll,
        eventPassthrough: !!modifiers.passive,
      };

      let pressTimer = null;
      let originalBodyStyle = {};

      // 事件处理器
      const start = (e) => {
        if (config.shouldStart(e)) {
          // 阻止默认行为（可选）
          if (e.cancelable && config.disableScroll) {
            e.preventDefault();
          }

          trigger(e);
          startTimer(e);
          addEndListeners();

          // 禁用滚动（移动端优化）
          if (config.disableScroll) {
            originalBodyStyle = {
              overflow: document.body.style.overflow,
              touchAction: document.body.style.touchAction,
            };
            document.body.style.overflow = "hidden";
            document.body.style.touchAction = "none";
          }
        }
      };

      const trigger = (e) => {
        handler({
          type: "longpress",
          originalEvent: e,
          timeStamp: performance.now(),
        });
      };

      const startTimer = (e) => {
        trigger(e); // 立即触发第一次
        pressTimer = setInterval(() => trigger(e), config.interval);
      };

      // 清理方法
      const cleanUp = () => {
        clearInterval(pressTimer);
        pressTimer = null;
        removeEndListeners(el);

        // 恢复滚动
        if (config.disableScroll) {
          document.body.style.overflow = originalBodyStyle.overflow;
          document.body.style.touchAction = originalBodyStyle.touchAction;
        }
      };

      // 事件监听管理
      const addEndListeners = () => {
        el._longpressEvents.end.forEach(([event, listener]) => {
          el.addEventListener(
            event,
            listener,
            config.eventPassthrough ? { passive: true } : null
          );
        });
      };

      // 保存事件引用用于解绑
      el._longpressEvents = {
        start: [
          ["mousedown", start],
          ["touchstart", start, { passive: config.eventPassthrough }],
        ],
        end: [
          ["mouseup", cleanUp],
          ["touchend", cleanUp],
          ["mouseleave", cleanUp],
          ["dragstart", cleanUp],
        ],
      };

      // 绑定事件
      el._longpressEvents.start.forEach(([event, listener, options]) => {
        el.addEventListener(event, listener, options);
      });
    },

    unbind(el) {
      // 清理所有事件监听
      el._longpressEvents.start.forEach(([event, listener, options]) => {
        el.removeEventListener(event, listener, options);
      });
      removeEndListeners(el);
      clearInterval(el._longpressTimer);
      delete el._longpressEvents;
    },
  };

  // 全局注册
  Vue.directive("longpress", Longpress);
})();
