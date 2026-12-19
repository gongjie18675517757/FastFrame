<template>
  <v-card>
    <v-toolbar flat density="compact" color="transparent">
      <v-toolbar-title>
        <h4>Message</h4>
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
              <v-avatar>
                <img :src="item.avatar">
              </v-avatar>
            </template>
            
              <v-list-item-title><span v-html="sanitize(item.title)"></span></v-list-item-title>
              <v-list-item-subtitle><span v-html="sanitize(item.subtitle)"></span></v-list-item-subtitle>
            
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
        avatar: 'https://randomuser.me/api/portraits/men/1.jpg',
        title: 'Brunch this weekend?',
        subtitle:
          "<span class='text-high-emphasis'>Ali Connors</span> &mdash; I'll be in your neighborhood ?"
      },
      { divider: true, inset: true },
      {
        avatar: 'https://randomuser.me/api/portraits/men/2.jpg',
        title: 'Summer BBQ <span class="text-grey text-grey-lighten-1">4</span>',
        subtitle:
          "<span class='text-high-emphasis'>to Alex, Scott, Jennifer</span> &mdash; Wish I could come, but I'm out of town this weekend."
      },
      { divider: true, inset: true },
      {
        avatar: 'https://randomuser.me/api/portraits/men/3.jpg',
        title: 'Oui oui',
        subtitle:
          "<span class='text-high-emphasis'>Sandra Adams</span> &mdash; Do you have Paris recommendations? Have you ever been?"
      },
      { divider: true, inset: true },
      {
        avatar: 'https://randomuser.me/api/portraits/men/1.jpg',
        title: 'Dash',
        subtitle:
          "<span class='text-high-emphasis'>Sandra Adams</span> &mdash; Do you have Paris recommendations? Have you ever been?"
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
