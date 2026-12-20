<template>
  <v-card class="elevation-0">
    <v-toolbar flat density="compact" color="transparent">
      <v-toolbar-title>
        <h4>Notification</h4>
      </v-toolbar-title>
    </v-toolbar>
    <v-divider></v-divider>
    <v-card-text class="pa-0">
      <v-list lines="two" class="pa-0">
        <template v-for="(item, index) in items">
          <v-list-subheader v-if="item.header" :key="item.header">{{ item.header }}</v-list-subheader>
          <v-divider v-else-if="item.divider" :key="index"></v-divider>
          <v-list-item v-else :key="item.title" @click="handleClick">
            <template #prepend>
              <v-avatar :color="item.color">
                <v-icon dark>{{item.icon}}</v-icon>
              </v-avatar>
            </template>
            
              <v-list-item-subtitle><span v-html="sanitize(item.title)"></span></v-list-item-subtitle>
            
            <template #append>
              <span class="text-caption">{{item.timeLabel}}</span>
            </template>
          </v-list-item>
        </template>
      </v-list>
      <v-divider></v-divider>
      <v-btn block variant="text" class="ma-0">All</v-btn>
      <v-divider></v-divider>
    </v-card-text>
  </v-card>
</template>

<script>

import { sanitizeHtml } from '@/utils/sanitize'

export default {
  data: () => ({
    items: [
      {
        title: 'New user registered',
        color: 'light-green',
        icon: 'account_circle',
        timeLabel: 'Just now'
      },
      { divider: true, inset: true },
      {
        title: 'New order received',
        color: 'light-blue',
        icon: 'shopping_cart',
        timeLabel: '2 min ago'
      },
      { divider: true, inset: true },
      {
        title: 'New payment made',
        color: 'cyan',
        icon: 'payment',
        timeLabel: '24 min ago'
      },
      { divider: true, inset: true },
      {
        title: 'New message from Michael',
        color: 'red',
        icon: 'email',
        timeLabel: '1 hour ago'
      }
    ]
  }),
  methods: {
    handleClick(){},
    sanitize(html) {
      return sanitizeHtml(html)
    }
  }
}
</script>
