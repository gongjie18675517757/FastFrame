<template>
  <v-card>
    <v-toolbar flat density="compact" color="transparent">
      <v-toolbar-title>
        <h4>项目</h4>
      </v-toolbar-title>
      <v-spacer></v-spacer>
      <v-btn icon>
        <v-icon>more_vert</v-icon>
      </v-btn>
    </v-toolbar>
    <v-divider></v-divider>
    <v-card-text class="pa-0">
      <template>
        <v-data-table :headers="headers" :items="projects" hide-default-footer class="elevation-0">
          <template #item="{ item }">
          <tr>
            <td>
              <v-avatar size="36px">
                <img :src="item.avatar" :alt="item.username" />
              </v-avatar>
            </td>
            <td>{{ item.name }}</td>
            <td class="text-left">{{ item.deadline }}</td>
            <td class="text-left">
              <v-progress-linear :model-value="item.progress" height="5" :color="item.color"></v-progress-linear>
            </td>
            <td class="text-right">
              <v-btn variant="text" icon color="grey">
                <v-icon>edit</v-icon>
              </v-btn>
              <v-btn variant="text" icon color="grey">
                <v-icon>delete</v-icon>
              </v-btn>
            </td>
          </tr>
          </template>
        </v-data-table>
      </template>
      <v-divider></v-divider>
    </v-card-text>
  </v-card>
</template>

<script>
import timg from "@/assets/timg.jpg";
export default {
  data() {
    return {
      headers: [
        {
          title: "",
          align: "center",
          sortable: false,
          key: "avatar"
        },
        {
          title: "名称",
          align: "left",
          key: "name"
        },
        { title: "时间", key: "deadline" },
        { title: "进度", key: "progress" },
        { title: "操作", key: "action", align: "right" }
      ]
    };
  },
  computed: {
    projects() {
      return [
        {
          username: "Dessie",
          avatar: timg,
          name: "Template PSD",
          deadline: "2 days later",
          progress: 90,
          color: "pink"
        },
        {
          username: "Jakayla",
          avatar: timg,
          name: "Logo Design",
          deadline: "1 weeks later",
          progress: 70,
          color: "success"
        },
        {
          username: "Ludwiczakpawel",
          avatar: timg,
          name: "REST API",
          deadline: "1 Month later",
          progress: 50,
          color: "info"
        },
        {
          username: "Damenleeturks",
          avatar: timg,
          name: "API Unit Test",
          deadline: "2 Month later",
          progress: 30,
          color: "teal"
        },
        {
          username: "Caspergrl",
          avatar: timg,
          name: "Project Deploy",
          deadline: "half year later",
          progress: 15,
          color: "grey"
        }
      ];
    }
  }
};
</script>
