<template>
  <div id="pageDashboard">
    <v-container fluid>
      <v-row>
        <v-col lg="3" sm="6" cols="12" v-for="(item,index) in miniStatistics" :key="index">
          <MiniStatistic v-bind="item"/>
        </v-col>
        <v-col lg="4" sm="12" cols="12" v-for="(item,index) in trending" :key="'c-trending'+index">
          <CircleStatistic
            :title="item.subheading"
            :sub-title="item.headline"
            :caption="item.caption"
            :icon="item.icon.label"
            :color="item.linear.color"
            :value="item.linear.value"
          />
        </v-col>
        <v-col lg="7" sm="12" cols="12">
          <plain-table></plain-table>
        </v-col>
        <v-col lg="5" sm="12" cols="12">
          <plain-table-order></plain-table-order>
        </v-col>     
      </v-row>
    </v-container>
  </div>
</template>

<script>
import MiniStatistic from './MiniStatistic.vue'
import CircleStatistic from './CircleStatistic.vue'
import PlainTable from './PlainTable.vue';
import PlainTableOrder from './PlainTableOrder.vue';

export default {
  components: {
    MiniStatistic,
    CircleStatistic,
    PlainTable,
    PlainTableOrder
  },
  data() {
    return {
      miniStatistics: [
        {
          icon: 'fa fa-facebook',
          title: '100+',
          subTitle: 'Likes',
          color: 'indigo'
        },
        {
          icon: 'fa fa-google',
          title: '150+',
          subTitle: 'Connections',
          color: 'red'
        },
        {
          icon: 'fa fa-twitter',
          title: '200+',
          subTitle: 'Followers',
          color: 'light-blue'
        },
        {
          icon: 'fa fa-instagram',
          title: '20+',
          subTitle: 'Shots',
          color: 'purple'
        }
      ],
      trending: [
        {
          subheading: 'Email',
          headline: '15+',
          caption: 'email opens',
          percent: 15,
          icon: {
            label: 'email',
            color: 'info'
          },
          linear: {
            value: 15,
            color: 'info'
          }
        },
        {
          subheading: 'Tasks',
          headline: '90%',
          caption: 'tasks completed.',
          percent: 90,
          icon: {
            label: 'list',
            color: 'primary'
          },
          linear: {
            value: 90,
            color: 'success'
          }
        },
        {
          subheading: 'Issues',
          headline: '100%',
          caption: 'issues fixed.',
          percent: 100,
          icon: {
            label: 'bug_report',
            color: 'primary'
          },
          linear: {
            value: 100,
            color: 'error'
          }
        }
      ]
    }
  }
}
</script>

<style>
</style>
