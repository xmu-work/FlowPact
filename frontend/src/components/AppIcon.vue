<script setup lang="ts">
import { computed } from 'vue';

const props = withDefaults(
  defineProps<{
    name: string;
    size?: number;
  }>(),
  {
    size: 18
  }
);

const iconPaths: Record<string, string[]> = {
  dashboard: ['M4 4h7v7H4zM13 4h7v4h-7zM13 10h7v10h-7zM4 13h7v7H4z'],
  diagram: ['M5 3h9l5 5v13H5zM14 3v6h5M8 13h8M8 17h6'],
  users: [
    'M9 11a3 3 0 1 0 0-6 3 3 0 0 0 0 6z',
    'M3 20c.6-3.5 2.6-5.3 6-5.3s5.4 1.8 6 5.3M16 5h5M18.5 2.5v5'
  ],
  trash: ['M4 7h16M9 7V4h6v3M7 7l1 14h8l1-14M10 11v6M14 11v6'],
  plus: ['M12 5v14M5 12h14'],
  folder: ['M3 6h7l2 2h9v11H3z'],
  search: ['M11 18a7 7 0 1 0 0-14 7 7 0 0 0 0 14zM20 20l-4-4'],
  upload: ['M12 16V4M7 9l5-5 5 5M5 14v5h14v-5'],
  list: ['M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01'],
  grid: ['M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z'],
  clock: ['M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 7v5l3.5 2'],
  chevronLeft: ['M15 18l-6-6 6-6'],
  chevronRight: ['M9 18l6-6-6-6'],
  arrowLeft: ['M19 12H5M11 18l-6-6 6-6'],
  save: ['M5 3h12l2 2v16H5zM8 3v6h8V3M8 15h8'],
  download: ['M12 4v12M7 11l5 5 5-5M5 20h14'],
  image: ['M4 4h16v16H4zM8 14l3-3 3 3 2-2 4 4M9 9h.01'],
  code: ['M8 7l-5 5 5 5M16 7l5 5-5 5M14 4l-4 16'],
  logout: ['M10 5H5v14h5M14 8l4 4-4 4M8 12h10'],
  reset: ['M4 12a8 8 0 1 0 2.3-5.7L4 8M4 4v4h4'],
  more: ['M5 12h.01M12 12h.01M19 12h.01'],
  edit: ['M4 20h4l11-11-4-4L4 16zM13 7l4 4'],
  copy: ['M8 8h11v11H8zM5 5h10v3M5 5v11h3'],
  move: ['M3 6h7l2 2h9v11H3zM12 10v6M9 13l3-3 3 3'],
  share: ['M8 12a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5zM17 9a2 2 0 1 0 0-4 2 2 0 0 0 0 4zM17 20a2 2 0 1 0 0-4 2 2 0 0 0 0 4zM10 10l5-2M10 14l5 3'],
  restore: ['M4 10a8 8 0 1 1 2.3 7.7M4 4v6h6M12 8v4l3 2'],
  check: ['M5 12l4 4L19 6']
};

const paths = computed(() => iconPaths[props.name] ?? iconPaths.diagram);
</script>

<template>
  <svg
    :width="size"
    :height="size"
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="1.8"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
  >
    <path v-for="path in paths" :key="path" :d="path" />
  </svg>
</template>
