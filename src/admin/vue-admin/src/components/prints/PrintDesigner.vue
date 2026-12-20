<template>
  <v-container fluid class="print-designer">
    <v-row>
      <!-- Left Toolbar -->
      <v-col cols="2" class="toolbar">
        <v-card>
          <v-card-title>工具栏</v-card-title>
          <v-card-text>
            <v-list>
              <v-list-item v-for="(tool, index) in tools" :key="index" @click="addElement(tool.type)">
                <v-list-item-icon>
                  <v-icon>{{ tool.icon }}</v-icon>
                </v-list-item-icon>
                <v-list-item-title>{{ tool.name }}</v-list-item-title>
              </v-list-item>
            </v-list>
          </v-card-text>
        </v-card>
      </v-col>

      <!-- Center Canvas -->
      <v-col cols="8" class="canvas-container">
        <v-card class="canvas-wrapper">
          <!-- Horizontal scale numbers -->
          <div class="scale-container horizontal">
            <div v-for="(number) in scaleNumbers.filter(n => n.type === 'horizontal')" 
                 :key="`h-${number.value}`"
                 class="scale-number horizontal"
                 :style="number.style">
              {{ number.value }}cm
            </div>
          </div>
          <!-- Vertical scale numbers -->
          <div class="scale-container vertical">
            <div v-for="(number) in scaleNumbers.filter(n => n.type === 'vertical')" 
                 :key="`v-${number.value}`"
                 class="scale-number vertical"
                 :style="number.style">
              {{ number.value }}cm
            </div>
          </div>
          <div class="canvas" ref="canvas" :style="canvasStyle">
            <div class="grid">
              <div v-for="(line) in gridLines" 
                   :key="`${line.type}-${line.position}`"
                   class="grid-line"
                   :class="{ major: line.isMajor }"
                   :style="line.style">
              </div>
            </div>
            <div v-for="(element, index) in elements" 
                 :key="index"
                 class="element"
                 :class="{ selected: selectedElement === element }"
                 :style="getElementStyle(element)"
                 @click="selectElement(element)"
                 @mousedown="startDrag($event, element)">
              <component :is="element.type" :element="element" />
              <template v-if="selectedElement === element">
                <div class="resize-handle nw" @mousedown="startResize($event, element, 'nw')"></div>
                <div class="resize-handle ne" @mousedown="startResize($event, element, 'ne')"></div>
                <div class="resize-handle sw" @mousedown="startResize($event, element, 'sw')"></div>
                <div class="resize-handle se" @mousedown="startResize($event, element, 'se')"></div>
              </template>
            </div>
          </div>
        </v-card>
      </v-col>

      <!-- Right Properties Panel -->
      <v-col cols="2" class="properties-panel">
        <v-card v-if="selectedElement">
          <v-card-title>元素属性</v-card-title>
          <v-card-text>
            <v-text-field
              v-model="selectedElement.x"
              label="X位置 (mm)"
              type="number"
              @input="updateElement"
            />
            <v-text-field
              v-model="selectedElement.y"
              label="Y位置 (mm)"
              type="number"
              @input="updateElement"
            />
            <v-text-field
              v-model="selectedElement.width"
              label="宽度 (mm)"
              type="number"
              @input="updateElement"
            />
            <v-text-field
              v-model="selectedElement.height"
              label="高度 (mm)"
              type="number"
              @input="updateElement"
            />
            <v-text-field
              v-if="selectedElement.type === 'textElement'"
              v-model="selectedElement.content"
              label="文本内容"
              @input="updateElement"
            />
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </v-container>
</template>

<script>
export default {
  name: 'PrintDesigner',
  components: {
    textElement: {
      props: ['element'],
      render(h) {
        return h('div', this.element.content)
      }
    },
    imageElement: {
      props: ['element'],
      render(h) {
        return h('img', {
          attrs: {
            src: this.element.src
          },
          style: {
            width: '100%',
            height: '100%',
            'object-fit': 'contain'
          }
        })
      }
    },
    rectangle: {
      props: ['element'],
      render(h) {
        return h('div', {
          style: {
            width: '100%',
            height: '100%',
            border: '1px solid black'
          }
        })
      }
    },
    lineElement: {
      props: ['element'],
      render(h) {
        return h('div', {
          style: {
            width: '100%',
            height: '1px',
            background: 'black'
          }
        })
      }
    }
  },
  data() {
    return {
      paperSizes: [
        { name: 'A3', width: 297, height: 420 },
        { name: 'A4', width: 210, height: 297 },
        { name: 'A5', width: 148, height: 210 }
      ],
      selectedPaperSize: { name: 'A4', width: 210, height: 297 },
      tools: [
        { name: '文本', type: 'textElement', icon: 'mdi-format-text' },
        { name: '图片', type: 'imageElement', icon: 'mdi-image' },
        { name: '矩形', type: 'rectangle', icon: 'mdi-rectangle' },
        { name: '横线', type: 'lineElement', icon: 'mdi-minus' }
      ],
      elements: [],
      selectedElement: null,
      isDragging: false,
      isResizing: false,
      dragStartX: 0,
      dragStartY: 0,
      elementStartX: 0,
      elementStartY: 0,
      elementStartWidth: 0,
      elementStartHeight: 0,
      resizeDirection: null
    }
  },
  computed: {
    canvasStyle() {
      return {
        width: `${this.selectedPaperSize.width}mm`,
        height: `${this.selectedPaperSize.height}mm`,
        position: 'relative'
      }
    },
    gridLines() {
      const lines = []
      // Horizontal lines (every 5mm)
      for (let y = 0; y <= this.selectedPaperSize.height; y += 5) {
        lines.push({
          type: 'horizontal',
          position: y,
          isMajor: y % 10 === 0,
          style: {
            top: `${y}mm`,
            left: '0',
            width: '100%',
            height: '1px',
            backgroundColor: y % 10 === 0 ? '#bbb' : '#ddd'
          }
        })
      }
      // Vertical lines (every 5mm)
      for (let x = 0; x <= this.selectedPaperSize.width; x += 5) {
        lines.push({
          type: 'vertical',
          position: x,
          isMajor: x % 10 === 0,
          style: {
            left: `${x}mm`,
            top: '0',
            height: '100%',
            width: '1px',
            backgroundColor: x % 10 === 0 ? '#bbb' : '#ddd'
          }
        })
      }
      return lines
    },
    scaleNumbers() {
      const numbers = []
      // Horizontal scale numbers (every 1cm)
      for (let x = 10; x < this.selectedPaperSize.width; x += 10) {
        numbers.push({
          type: 'horizontal',
          value: x / 10,
          style: {
            left: `${x + 20}mm`,
            top: '0',
            transform: 'translateX(-50%)'
          }
        })
      }
      // Vertical scale numbers (every 1cm)
      for (let y = 10; y < this.selectedPaperSize.height; y += 10) {
        numbers.push({
          type: 'vertical',
          value: y / 10,
          style: {
            top: `${y + 20}mm`,
            left: '0',
            transform: 'translateY(-50%)'
          }
        })
      }
      return numbers
    }
  },
  methods: {
    addElement(type) {
      const element = {
        type,
        x: 10,
        y: 10,
        width: 50,
        height: 20,
        content: type === 'textElement' ? '新文本' : '',
        src: type === 'imageElement' ? '' : undefined
      }
      this.elements.push(element)
      this.selectElement(element)
    },
    selectElement(element) {
      this.selectedElement = element
    },
    getElementStyle(element) {
      return {
        position: 'absolute',
        left: `${element.x}mm`,
        top: `${element.y}mm`,
        width: `${element.width}mm`,
        height: `${element.height}mm`,
        cursor: 'move'
      }
    },
    startDrag(event, element) {
      if (this.selectedElement !== element) return
      this.isDragging = true
      this.dragStartX = event.clientX
      this.dragStartY = event.clientY
      this.elementStartX = element.x
      this.elementStartY = element.y
      document.addEventListener('mousemove', this.onDrag)
      document.addEventListener('mouseup', this.stopDrag)
    },
    onDrag(event) {
      if (!this.isDragging) return
      const dx = event.clientX - this.dragStartX
      const dy = event.clientY - this.dragStartY
      
      // Convert pixels to mm (assuming 96 DPI)
      const mmPerPixel = 25.4 / 96
      const newX = Math.round(this.elementStartX + dx * mmPerPixel)
      const newY = Math.round(this.elementStartY + dy * mmPerPixel)
      
      // Ensure element stays within canvas bounds
      this.selectedElement.x = Math.max(0, Math.min(newX, this.selectedPaperSize.width - this.selectedElement.width))
      this.selectedElement.y = Math.max(0, Math.min(newY, this.selectedPaperSize.height - this.selectedElement.height))
    },
    stopDrag() {
      this.isDragging = false
      document.removeEventListener('mousemove', this.onDrag)
      document.removeEventListener('mouseup', this.stopDrag)
    },
    updateElement() {
      // Ensure element stays within canvas bounds
      if (this.selectedElement) {
        this.selectedElement.x = Math.max(0, Math.min(this.selectedElement.x, this.selectedPaperSize.width - this.selectedElement.width))
        this.selectedElement.y = Math.max(0, Math.min(this.selectedElement.y, this.selectedPaperSize.height - this.selectedElement.height))
      }
    },
    startResize(event, element, direction) {
      if (this.selectedElement !== element) return
      event.stopPropagation()
      this.isResizing = true
      this.resizeDirection = direction
      this.dragStartX = event.clientX
      this.dragStartY = event.clientY
      this.elementStartX = element.x
      this.elementStartY = element.y
      this.elementStartWidth = element.width
      this.elementStartHeight = element.height
      document.addEventListener('mousemove', this.onResize)
      document.addEventListener('mouseup', this.stopResize)
    },
    onResize(event) {
      if (!this.isResizing) return
      const dx = event.clientX - this.dragStartX
      const dy = event.clientY - this.dragStartY
      
      // Convert pixels to mm (assuming 96 DPI)
      const mmPerPixel = 25.4 / 96
      const deltaX = Math.round(dx * mmPerPixel)
      const deltaY = Math.round(dy * mmPerPixel)
      
      const minSize = 5 // Minimum size in mm
      
      switch (this.resizeDirection) {
        case 'nw':
          this.selectedElement.x = Math.max(0, this.elementStartX + deltaX)
          this.selectedElement.y = Math.max(0, this.elementStartY + deltaY)
          this.selectedElement.width = Math.max(minSize, this.elementStartWidth - deltaX)
          this.selectedElement.height = Math.max(minSize, this.elementStartHeight - deltaY)
          break
        case 'ne':
          this.selectedElement.y = Math.max(0, this.elementStartY + deltaY)
          this.selectedElement.width = Math.max(minSize, this.elementStartWidth + deltaX)
          this.selectedElement.height = Math.max(minSize, this.elementStartHeight - deltaY)
          break
        case 'sw':
          this.selectedElement.x = Math.max(0, this.elementStartX + deltaX)
          this.selectedElement.width = Math.max(minSize, this.elementStartWidth - deltaX)
          this.selectedElement.height = Math.max(minSize, this.elementStartHeight + deltaY)
          break
        case 'se':
          this.selectedElement.width = Math.max(minSize, this.elementStartWidth + deltaX)
          this.selectedElement.height = Math.max(minSize, this.elementStartHeight + deltaY)
          break
      }
      
      // Ensure element stays within canvas bounds
      this.selectedElement.x = Math.min(this.selectedElement.x, this.selectedPaperSize.width - this.selectedElement.width)
      this.selectedElement.y = Math.min(this.selectedElement.y, this.selectedPaperSize.height - this.selectedElement.height)
    },
    stopResize() {
      this.isResizing = false
      this.resizeDirection = null
      document.removeEventListener('mousemove', this.onResize)
      document.removeEventListener('mouseup', this.stopResize)
    }
  },
  mounted() {
    // Add keyboard event listeners for arrow keys
    window.addEventListener('keydown', (event) => {
      if (!this.selectedElement) return
      
      switch (event.key) {
        case 'ArrowLeft':
          this.selectedElement.x = Math.max(0, this.selectedElement.x - 1)
          break
        case 'ArrowRight':
          this.selectedElement.x = Math.min(this.selectedPaperSize.width - this.selectedElement.width, this.selectedElement.x + 1)
          break
        case 'ArrowUp':
          this.selectedElement.y = Math.max(0, this.selectedElement.y - 1)
          break
        case 'ArrowDown':
          this.selectedElement.y = Math.min(this.selectedPaperSize.height - this.selectedElement.height, this.selectedElement.y + 1)
          break
      }
    })
  }
}
</script>

<style scoped>
.print-designer {
  height: 100vh;
  padding: 20px;
}

.toolbar {
  height: 100%;
}

.canvas-container {
  display: flex;
  justify-content: center;
  align-items: center;
}

.canvas-wrapper {
  position: relative;
  padding: 0;
  background: #f5f5f5;
  border-radius: 4px;
  display: flex;
  flex-direction: column;
  align-items: center;
}

.scale-container {
  position: absolute;
  pointer-events: none;
  z-index: 1;
}

.scale-container.horizontal {
  top: 0;
  left: 20mm;
  right: 0;
  height: 20mm;
  display: flex;
  justify-content: space-between;
}

.scale-container.vertical {
  left: 0;
  top: 20mm;
  bottom: 0;
  width: 20mm;
  display: flex;
  flex-direction: column;
  justify-content: space-between;
}

.scale-number {
  font-size: 10px;
  color: #666;
  background: rgba(255, 255, 255, 0.8);
  padding: 2px 4px;
  border-radius: 2px;
  pointer-events: none;
  position: absolute;
}

.scale-number.horizontal {
  transform: translateX(-50%);
}

.scale-number.vertical {
  transform: translateY(-50%);
  writing-mode: vertical-lr;
  text-orientation: mixed;
}

.canvas {
  background: white;
  box-shadow: 0 0 10px rgba(0, 0, 0, 0.1);
  position: relative;
  margin: 20mm 20mm 0 20mm;
}

.element {
  position: absolute;
  user-select: none;
}

.element.selected {
  outline: 2px solid #1976d2;
}

.resize-handle {
  position: absolute;
  width: 8px;
  height: 8px;
  background: white;
  border: 1px solid #1976d2;
  z-index: 1;
}

.resize-handle.nw {
  top: -4px;
  left: -4px;
  cursor: nw-resize;
}

.resize-handle.ne {
  top: -4px;
  right: -4px;
  cursor: ne-resize;
}

.resize-handle.sw {
  bottom: -4px;
  left: -4px;
  cursor: sw-resize;
}

.resize-handle.se {
  bottom: -4px;
  right: -4px;
  cursor: se-resize;
}

.properties-panel {
  height: 100%;
}

.grid {
  position: absolute;
  top: 0;
  left: 0;
  right: 0;
  bottom: 0;
  pointer-events: none;
}

.grid-line {
  position: absolute;
  pointer-events: none;
}

.grid-line.major {
  background-color: #bbb;
}

.grid-line:not(.major) {
  background-color: #ddd;
}
</style>
