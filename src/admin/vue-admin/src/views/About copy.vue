<template>
  <v-app>
    <v-container>
      <div id="lf-container"></div>
      <v-btn @click="saveFlow">保存</v-btn>
    </v-container>
  </v-app>
</template>

<script>
import LogicFlow from '@logicflow/core';
import '@logicflow/core/dist/style/index.css';
import Vuetify from 'vuetify';
import 'vuetify/dist/vuetify.min.css';

export default {
  name: 'App',
  data() {
    return {
      lf: null
    };
  },
  mounted() {
    this.initLogicFlow();
  },
  methods: {
    initLogicFlow() {
      this.lf = new LogicFlow({
        container: document.getElementById('lf-container'),
        width: 800,
        height: 600
      });

      // 注册自定义节点
      this.registerNodes();

      // 添加开始节点
      this.lf.addNode({
        type: 'start-node',
        x: 100,
        y: 100
      });

      // 添加结束节点
      this.lf.addNode({
        type: 'end-node',
        x: 700,
        y: 100
      });
    },
    registerNodes() {
      const { lf } = this;

      // 开始节点
      lf.register({
        type: 'start-node',
        view: {
          getShape: ({ model }) => {
            return `
              <circle cx="${model.x}" cy="${model.y}" r="20" fill="green" />
              <text x="${model.x}" y="${model.y}" text-anchor="middle" dy=".3em" fill="white">开始</text>
            `;
          }
        },
        model: {
          getOutPorts() {
            return [
              {
                x: this.x,
                y: this.y + 20,
                type: 'right'
              }
            ];
          }
        }
      });

      // 结束节点
      lf.register({
        type: 'end-node',
        view: {
          getShape: ({ model }) => {
            return `
              <circle cx="${model.x}" cy="${model.y}" r="20" fill="red" />
              <text x="${model.x}" y="${model.y}" text-anchor="middle" dy=".3em" fill="white">结束</text>
            `;
          }
        },
        model: {
          getInPorts() {
            return [
              {
                x: this.x,
                y: this.y - 20,
                type: 'left'
              }
            ];
          }
        }
      });

      // 条件节点
      lf.register({
        type: 'condition-node',
        view: {
          getShape: ({ model }) => {
            return `
              <polygon points="${model.x - 20},${model.y} ${model.x},${model.y - 20} ${model.x + 20},${model.y} ${model.x},${model.y + 20}" fill="yellow" />
              <text x="${model.x}" y="${model.y}" text-anchor="middle" dy=".3em">条件</text>
            `;
          }
        },
        model: {
          getOutPorts() {
            return [
              {
                x: this.x,
                y: this.y + 20,
                type: 'right'
              }
            ];
          },
          getInPorts() {
            return [
              {
                x: this.x,
                y: this.y - 20,
                type: 'left'
              }
            ];
          }
        }
      });

      // 审批节点
      lf.register({
        type: 'approval-node',
        view: {
          getShape: ({ model }) => {
            return `
              <rect x="${model.x - 30}" y="${model.y - 20}" width="60" height="40" fill="blue" />
              <text x="${model.x}" y="${model.y}" text-anchor="middle" dy=".3em" fill="white">审批</text>
            `;
          }
        },
        model: {
          getOutPorts() {
            return [
              {
                x: this.x,
                y: this.y + 20,
                type: 'right'
              }
            ];
          },
          getInPorts() {
            return [
              {
                x: this.x,
                y: this.y - 20,
                type: 'left'
              }
            ];
          }
        }
      });

      // 抄送节点
      lf.register({
        type: 'cc-node',
        view: {
          getShape: ({ model }) => {
            return `
              <rect x="${model.x - 30}" y="${model.y - 20}" width="60" height="40" fill="gray" />
              <text x="${model.x}" y="${model.y}" text-anchor="middle" dy=".3em" fill="white">抄送</text>
            `;
          }
        },
        model: {
          getOutPorts() {
            return [
              {
                x: this.x,
                y: this.y + 20,
                type: 'right'
              }
            ];
          },
          getInPorts() {
            return [
              {
                x: this.x,
                y: this.y - 20,
                type: 'left'
              }
            ];
          }
        }
      });
    },
    saveFlow() {
      const data = this.lf.getGraphData();
      // 验证连线逻辑和死循环
      if (this.validateFlow(data)) {
        console.log('保存成功', data);
        // 这里可以添加实际的保存逻辑，如发送到后端
      } else {
        console.error('连线逻辑错误或存在死循环');
      }
    },
    validateFlow(data) {
      // 简单的验证：检查每个节点是否只有一个出口
      const nodes = data.nodes;
      const edges = data.edges;

      for (const node of nodes) {
        const outEdges = edges.filter(edge => edge.sourceNodeId === node.id);
        if (outEdges.length > 1) {
          return false;
        }
      }

      // 检查死循环（简单的深度优先搜索）
      const visited = new Set();
      const stack = [];
      const startNodes = nodes.filter(node => node.type === 'start-node');
      if (startNodes.length === 0) {
        return false;
      }
      stack.push(startNodes[0].id);

      while (stack.length > 0) {
        const currentNodeId = stack.pop();
        if (visited.has(currentNodeId)) {
          return false;
        }
        visited.add(currentNodeId);
        const outEdges = edges.filter(edge => edge.sourceNodeId === currentNodeId);
        for (const edge of outEdges) {
          stack.push(edge.targetNodeId);
        }
      }

      return true;
    }
  }
};
</script>

<style>
#lf-container {
  border: 1px solid #ccc;
  margin-bottom: 20px;
}
</style>