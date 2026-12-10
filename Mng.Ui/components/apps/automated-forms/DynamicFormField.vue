<script setup lang="ts">
import { computed, watch } from 'vue';
import { useDatasetStore } from '@/stores/apps/dataset';
import { useFieldLabel } from '@/composables/useFieldLabel';
import { useAfRelationPicker } from '@/composables/useAfRelationPicker';
import { useOcDatasetPicker } from '@/composables/useOcDatasetPicker';
import OcLookupDatasetPickerField from '@/components/apps/operation-core/OcLookupDatasetPickerField.client.vue';
import {
  collectLookupIdsFromValue,
  type OcLookupColumn,
  type OcLookupConfig,
  type OcLookupDefaultSort,
  type OcLookupSelection,
} from '@/utils/ocLookupFieldOptions';
import FileUploadField from './FileUploadField.vue';
import OcRichTextEditor from '@/components/apps/operation-core/OcRichTextEditor.client.vue';
import MngDirectoryPickerField from '@/components/shared/directory/MngDirectoryPickerField.vue';
import {
  parseAfStaticSelectItems,
  resolveChoiceWidget,
  resolveDirectoryPicker,
  resolveTextWidget,
  type AfChoiceWidget,
  type AfTextWidget,
} from '@/utils/afFormFieldPresentation';
import { formatTrDisplayDate } from '@/utils/trDisplayDate';

const props = defineProps<{
  field: any;
  modelValue: any;
  readonly?: boolean;
  disabled?: boolean;
  errorMessages?: string[];
  relationConfig?: {
    idField?: string; // Which field to use as value (default: '__dataId')
    displayField?: string; // Which field to display in dropdown
    filter?: string;
    labelFields?: string[];
    subtitleField?: string;
    codeField?: string;
    presentation?: 'autocomplete' | 'select' | 'picker';
    picker?: {
      labelField?: string;
      searchFields?: string[];
      pageSize?: number;
      columns?: OcLookupColumn[];
      defaultSort?: OcLookupDefaultSort | null;
      selection?: OcLookupSelection | null;
    };
  };
  form?: any; // Form object (for field label translation)
  datasetName?: string; // Dataset name (for field label translation)
  textWidget?: AfTextWidget;
  choiceWidget?: AfChoiceWidget;
  /** Edit modunda self-FK seçimini engellemek için (ör. anaTedarikciId) */
  excludeRelationId?: string | null;
}>();

const emit = defineEmits<{
  'update:modelValue': [value: any];
}>();

const datasetStore = useDatasetStore();
const { getFieldLabel, getOptionLabel } = useFieldLabel();

// Get field label with translation support
const fieldLabel = computed(() => {
  const label = getFieldLabel(props.field.name, props.field, props.form, props.datasetName);
  // Add asterisk for required fields
  return props.field.mandatory ? `${label} *` : label;
});

// Get field type icon
const fieldTypeIcon = computed(() => {
  const type = props.field.fieldType;
  const iconMap: Record<string, string> = {
    text: 'mdi-text',
    number: 'mdi-numeric',
    bool: 'mdi-toggle-switch',
    datetime: 'mdi-calendar-clock',
    object: 'mdi-code-json',
    relation: 'mdi-link-variant',
    persons: 'mdi-account-multiple',
    personGroups: 'mdi-account-group',
    incremental: 'mdi-auto-fix',
    file: 'mdi-file-upload',
    select: 'mdi-form-dropdown',
  };
  return iconMap[type] || 'mdi-form-select';
});

const fieldLayout = computed(() => props.form?.formConfig?.fieldLayout?.[props.field.name]);

const fieldHint = computed(() => {
  const fromLayout = fieldLayout.value?.hint;
  if (typeof fromLayout === 'string' && fromLayout.trim()) return fromLayout.trim();
  return props.field.description || '';
});

const effectiveTextWidget = computed(() =>
  props.textWidget ?? resolveTextWidget(fieldLayout.value)
);

const effectiveChoiceWidget = computed(() =>
  props.choiceWidget ?? resolveChoiceWidget(props.field.fieldType, fieldLayout.value)
);

const directoryPicker = computed(() => resolveDirectoryPicker(props.field.fieldType, fieldLayout.value));

const staticSelectItems = computed(() => {
  if (props.field.fieldType !== 'select') return [];
  return parseAfStaticSelectItems(props.field).map((item) => ({
    title: getOptionLabel(props.datasetName, props.field.name, item.value, item.label),
    value: item.value,
  }));
});

const THEME_COLORS = new Set(['primary', 'secondary', 'info', 'success', 'warning', 'error']);

const themeColorSelect = computed(() => {
  const items = staticSelectItems.value;
  return items.length > 0 && items.every((item) => THEME_COLORS.has(String(item.value)));
});

const isChoiceField = computed(() =>
  ['relation', 'persons', 'personGroups', 'select'].includes(props.field.fieldType)
);

const useSelectForChoice = computed(() => effectiveChoiceWidget.value === 'select');

// Helper function to extract ID from expanded relation/person/personGroup object
const extractIdFromObject = (item: any, fieldType: string): any => {
  if (typeof item !== 'object' || item === null) {
    return item;
  }
  
  // For person fields, prioritize id (which matches usersOptions value)
  if (fieldType === 'persons') {
    // Try id first (matches userStore.users[].id)
    if (item.id) return item.id;
    // Then try userId (alternative field name)
    if (item.userId) return item.userId;
    // Then try common ID fields
    if (item.__dataId) return item.__dataId;
    if (item._id) return item._id;
  }
  
  // For personGroup fields, prioritize id (which matches groupsOptions value)
  if (fieldType === 'personGroups') {
    // Try id first (matches groupStore.groups[].id)
    if (item.id) return item.id;
    // Then try groupId (alternative field name)
    if (item.groupId) return item.groupId;
    // Then try common ID fields
    if (item.__dataId) return item.__dataId;
    if (item._id) return item._id;
  }
  
  // For relation fields, try common ID fields
  if (fieldType === 'relation') {
    if (item.__dataId) return item.__dataId;
    if (item.id) return item.id;
    if (item._id) return item._id;
  }
  
  // If no ID found, return the item as is (might be a string ID already)
  return item;
};

// Local value for two-way binding
// For array fields, ensure value is always an array (or empty array if null/undefined)
// For relation/person/personGroup fields, convert expanded objects to IDs
const localValue = computed({
  get: () => {
    const value = props.modelValue;
    
    // Handle relation/person/personGroup fields: convert expanded objects to IDs
    if (props.field.fieldType === 'relation' || props.field.fieldType === 'persons' || props.field.fieldType === 'personGroups') {
      if (props.field.isArray) {
        if (value === null || value === undefined || value === '') {
          return [];
        }
        if (Array.isArray(value)) {
          // Convert each object to ID
          return value.map(item => extractIdFromObject(item, props.field.fieldType));
        }
        // Single value but field is array - convert to array and extract ID
        return [extractIdFromObject(value, props.field.fieldType)];
      } else {
        // Single value - extract ID from object if needed
        return extractIdFromObject(value, props.field.fieldType);
      }
    }
    
    // For other array fields, ensure we always return an array
    if (props.field.isArray) {
      if (value === null || value === undefined || value === '') {
        return [];
      }
      if (Array.isArray(value)) {
        return value;
      }
      // Single value but field is array - convert to array
      return [value];
    }
    
    return value;
  },
  set: (val) => {
    // For array fields, ensure we always store as array
    if (props.field.isArray) {
      if (val === null || val === undefined || val === '') {
        emit('update:modelValue', []);
      } else if (Array.isArray(val)) {
        emit('update:modelValue', val);
      } else {
        // Single value selected but field is array - convert to array
        emit('update:modelValue', [val]);
      }
    } else {
      emit('update:modelValue', val);
    }
  },
});

const relationIdField = computed(
  () => props.relationConfig?.idField || '__dataId'
);
const relationDisplayField = computed(
  () => props.relationConfig?.displayField || props.field.relationField || 'unvan'
);

const useRelationModal = computed(() => props.relationConfig?.presentation === 'picker');

const relationLookupConfig = computed<OcLookupConfig | null>(() => {
  if (!useRelationModal.value) return null;
  const picker = props.relationConfig?.picker;
  return {
    source: 'dataset',
    presentation: 'picker',
    valueField: relationIdField.value,
    labelField: picker?.labelField || relationDisplayField.value,
    staticItems: [],
    searchFields: picker?.searchFields ?? [],
    pageSize: picker?.pageSize ?? 20,
    filter: props.relationConfig?.filter || null,
    dependsOn: null,
    columns: picker?.columns ?? [],
    defaultSort: picker?.defaultSort ?? null,
    selection: picker?.selection ?? { mode: 'single' },
  };
});

const datasetPicker = useOcDatasetPicker(() => ({
  dataset: useRelationModal.value ? (props.field.relationDataset || '') : '',
  valueField: relationIdField.value,
  labelField: relationLookupConfig.value?.labelField || relationDisplayField.value,
  pageSize: relationLookupConfig.value?.pageSize ?? 20,
  baseFilter: props.relationConfig?.filter || null,
  searchFields: relationLookupConfig.value?.searchFields,
  defaultSort: relationLookupConfig.value?.defaultSort,
  columns: relationLookupConfig.value?.columns,
  displayFields: relationLookupConfig.value?.selection?.displayFields,
  displaySeparator: relationLookupConfig.value?.selection?.displaySeparator,
}));

const relationPicker = useAfRelationPicker(() => ({
  dataset: props.field.relationDataset || '',
  valueField: relationIdField.value,
  labelField: relationDisplayField.value,
  pageSize: useSelectForChoice.value ? 200 : 25,
  filter: props.relationConfig?.filter || null,
  excludeId: props.excludeRelationId ?? null,
  labelFields: props.relationConfig?.labelFields,
  subtitleField: props.relationConfig?.subtitleField,
  codeField: props.relationConfig?.codeField,
}));

const relationOptions = computed(() => relationPicker.items.value);
const relationLoading = computed(() => relationPicker.loading.value);

function relationMenuItemProps(itemProps: Record<string, unknown>) {
  const { subtitle: _subtitle, ...rest } = itemProps ?? {};
  return rest;
}

const allowAllRelationItems = () => true;

const loadRelationOptions = async (search = '') => {
  if (useRelationModal.value) return;
  if (props.field.fieldType !== 'relation' || !props.field.relationDataset) return;
  await relationPicker.fetchPage(search);
};

const onRelationSearch = (query: string) => {
  if (props.field.fieldType !== 'relation') return;
  if (useSelectForChoice.value) return;
  relationPicker.onSearchUpdate(query);
};

// Watch field type and load relation options
watch(() => props.field.fieldType, () => {
  if (props.field.fieldType === 'relation') {
    loadRelationOptions();
  }
}, { immediate: true });

watch(
  () => [props.field.fieldType, props.field.relationDataset, props.excludeRelationId, props.relationConfig?.filter],
  () => {
    if (props.field.fieldType === 'relation') loadRelationOptions();
  }
);

watch(
  () => localValue.value,
  (val) => {
    if (props.field.fieldType !== 'relation') return;
    if (useRelationModal.value) {
      void datasetPicker.ensureSelectedLabels(collectLookupIdsFromValue(val));
      return;
    }
    const id = props.field.isArray
      ? (Array.isArray(val) ? val[0] : null)
      : val;
    void relationPicker.ensureSelectedLabel(
      id != null && id !== '' ? String(id) : null
    );
  },
  { immediate: true }
);

// Object JSON value (for object type)
const objectJsonValue = computed({
  get: () => {
    if (props.field.fieldType === 'object' && localValue.value) {
      try {
        return JSON.stringify(localValue.value, null, 2);
      } catch {
        return '';
      }
    }
    return '';
  },
  set: (val: string) => {
    if (props.field.fieldType === 'object') {
      try {
        localValue.value = val ? JSON.parse(val) : null;
      } catch (error) {
        // Invalid JSON, keep as is
      }
    }
  },
});

// DateTime local value (for datetime type)
// Check if datetime field should show time
const showTime = computed(() => {
  if (props.field.fieldType === 'date') return false;
  if (props.field.fieldType === 'datetime' && props.field.datetimeOptions) {
    return props.field.datetimeOptions.showTime !== undefined ? props.field.datetimeOptions.showTime : true;
  }
  return true; // Default: show time
});

const formattedReadonlyDate = computed(() => formatTrDisplayDate(localValue.value) || '');

const datetimeLocalValue = computed({
  get: () => {
    if ((props.field.fieldType === 'datetime' || props.field.fieldType === 'date') && localValue.value) {
      try {
        const date = new Date(localValue.value);
        const year = date.getFullYear();
        const month = String(date.getMonth() + 1).padStart(2, '0');
        const day = String(date.getDate()).padStart(2, '0');
        
        if (showTime.value) {
          // Convert to local datetime-local format (YYYY-MM-DDTHH:mm)
          const hours = String(date.getHours()).padStart(2, '0');
          const minutes = String(date.getMinutes()).padStart(2, '0');
          return `${year}-${month}-${day}T${hours}:${minutes}`;
        } else {
          // Convert to date format (YYYY-MM-DD)
          return `${year}-${month}-${day}`;
        }
      } catch {
        return '';
      }
    }
    return '';
  },
  set: (val: string) => {
    if (props.field.fieldType === 'datetime' || props.field.fieldType === 'date') {
      if (val) {
        const date = new Date(val);
        localValue.value = date.toISOString();
      } else {
        localValue.value = null;
      }
    }
  },
});

// Rules based on field validation
const rules = computed(() => {
  const rulesArray: any[] = [];
  
  if (props.field.mandatory) {
    if (props.field.fieldType === 'bool') {
      // Boolean fields are always valid (they have a default value)
    } else if (props.field.isArray) {
      rulesArray.push((v: any) => {
        if (!v || (Array.isArray(v) && v.length === 0)) {
          return `${props.field.title || props.field.name} zorunludur`;
        }
        return true;
      });
    } else {
      rulesArray.push((v: any) => {
        if (v === null || v === undefined || v === '') {
          return `${props.field.title || props.field.name} zorunludur`;
        }
        return true;
      });
    }
  }
  
  if (props.field.validation) {
    const validation = props.field.validation;
    
    if (props.field.fieldType === 'text' && validation.minLength !== undefined) {
      rulesArray.push((v: string) => {
        if (!v) return true; // Mandatory check is separate
        if (v.length < validation.minLength!) {
          return `En az ${validation.minLength} karakter olmalıdır`;
        }
        return true;
      });
    }
    
    if (props.field.fieldType === 'text' && validation.maxLength !== undefined) {
      rulesArray.push((v: string) => {
        if (!v) return true;
        if (v.length > validation.maxLength!) {
          return `En fazla ${validation.maxLength} karakter olabilir`;
        }
        return true;
      });
    }
    
    if (props.field.fieldType === 'number' && validation.min !== undefined) {
      rulesArray.push((v: number) => {
        if (v === null || v === undefined || v === '') return true;
        if (v < validation.min!) {
          return `Minimum değer ${validation.min} olmalıdır`;
        }
        return true;
      });
    }
    
    if (props.field.fieldType === 'number' && validation.max !== undefined) {
      rulesArray.push((v: number) => {
        if (v === null || v === undefined || v === '') return true;
        if (v > validation.max!) {
          return `Maksimum değer ${validation.max} olmalıdır`;
        }
        return true;
      });
    }
    
    if (validation.pattern) {
      rulesArray.push((v: string) => {
        if (!v) return true;
        const regex = new RegExp(validation.pattern!);
        if (!regex.test(v)) {
          return `Geçerli bir format giriniz`;
        }
        return true;
      });
    }
  }
  
  return rulesArray;
});
</script>

<template>
  <MngDirectoryPickerField
    v-if="directoryPicker && (field.fieldType === 'text' || field.fieldType === 'persons' || field.fieldType === 'personGroups')"
    v-model="localValue"
    :entity="directoryPicker.entity"
    :group-value-key="directoryPicker.valueKey"
    :multiple="field.isArray"
    :label="fieldLabel"
    :disabled="disabled || readonly"
    :error-messages="errorMessages"
    density="comfortable"
  />

  <!-- Text Field (textbox) -->
  <v-text-field
    v-else-if="field.fieldType === 'text' && effectiveTextWidget === 'text'"
    v-model="localValue"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    :required="field.mandatory"
    :readonly="readonly"
    :disabled="disabled"
    :rules="rules"
    :error-messages="errorMessages"
    variant="outlined"
    clearable
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
  </v-text-field>

  <!-- Text Field (textarea) -->
  <div v-else-if="field.fieldType === 'text' && effectiveTextWidget === 'textarea'" class="mb-2">
    <div class="d-flex align-center ga-2 mb-2">
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis"></v-icon>
      <v-label class="text-body-1 font-weight-medium">{{ fieldLabel }}</v-label>
    </div>
    <v-textarea
      v-model="localValue"
      :hint="fieldHint"
      :persistent-hint="!!fieldHint"
      :required="field.mandatory"
      :readonly="readonly"
      :disabled="disabled"
      :rules="rules"
      :error-messages="errorMessages"
      variant="outlined"
      rows="4"
      auto-grow
      clearable
      density="comfortable"
    ></v-textarea>
  </div>

  <!-- Text Field (richtext) -->
  <div v-else-if="field.fieldType === 'text' && effectiveTextWidget === 'richtext'" class="mb-2">
    <div class="d-flex align-center ga-2 mb-2">
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis"></v-icon>
      <v-label class="text-body-1 font-weight-medium">{{ fieldLabel }}</v-label>
    </div>
    <OcRichTextEditor
      v-model="localValue"
      :disabled="readonly || disabled"
      :min-height="120"
    />
    <div v-if="errorMessages?.length" class="text-error text-caption mt-1">
      {{ errorMessages.join(', ') }}
    </div>
  </div>
  
  <!-- Number Field -->
  <v-text-field
    v-else-if="field.fieldType === 'number'"
    v-model.number="localValue"
    type="number"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    :required="field.mandatory"
    :readonly="readonly"
    :disabled="disabled"
    :rules="rules"
    :error-messages="errorMessages"
    variant="outlined"
    clearable
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
  </v-text-field>
  
  <!-- Boolean Field -->
  <div v-else-if="field.fieldType === 'bool'" class="mb-2">
    <div class="d-flex align-center ga-2 mb-1">
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis"></v-icon>
      <v-label class="text-body-1 font-weight-medium">{{ fieldLabel }}</v-label>
    </div>
    <v-switch
      v-model="localValue"
      :hint="fieldHint"
      :persistent-hint="!!fieldHint"
      :readonly="readonly"
      :disabled="disabled"
      color="primary"
      :error-messages="errorMessages"
      class="ml-2"
    ></v-switch>
  </div>
  
  <!-- DateTime Field -->
  <v-text-field
    v-else-if="(field.fieldType === 'datetime' || field.fieldType === 'date') && readonly"
    :model-value="formattedReadonlyDate"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    readonly
    :error-messages="errorMessages"
    variant="outlined"
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
  </v-text-field>
  <v-text-field
    v-else-if="field.fieldType === 'datetime' || field.fieldType === 'date'"
    v-model="datetimeLocalValue"
    :type="showTime ? 'datetime-local' : 'date'"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    :required="field.mandatory"
    :readonly="readonly"
    :disabled="disabled"
    :error-messages="errorMessages"
    variant="outlined"
    clearable
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
  </v-text-field>
  
  <!-- Object Field (JSON Textarea) -->
  <div v-else-if="field.fieldType === 'object'">
    <div class="d-flex align-center ga-2 mb-2">
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis"></v-icon>
      <v-label class="text-body-1 font-weight-medium">{{ fieldLabel }}</v-label>
    </div>
    <v-textarea
      v-model="objectJsonValue"
      :hint="fieldHint || 'JSON formatında object giriniz'"
      persistent-hint
      :required="field.mandatory"
      :readonly="readonly"
      :disabled="disabled"
      :error-messages="errorMessages"
      variant="outlined"
      rows="4"
      clearable
      density="comfortable"
    ></v-textarea>
  </div>
  
  <!-- Select Field (dataset static enum) -->
  <v-select
    v-else-if="field.fieldType === 'select' && useSelectForChoice"
    v-model="localValue"
    :items="staticSelectItems"
    item-title="title"
    item-value="value"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    :required="field.mandatory"
    :readonly="readonly"
    :disabled="disabled"
    :multiple="field.isArray"
    :rules="rules"
    :error-messages="errorMessages"
    variant="outlined"
    clearable
    chips
    :closable-chips="field.isArray"
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
    <template v-if="themeColorSelect" #selection="{ item }">
      <v-chip size="small" variant="tonal" :color="String(item.value)">{{ item.title }}</v-chip>
    </template>
    <template v-if="themeColorSelect" #item="{ props: itemProps, item }">
      <v-list-item v-bind="itemProps" title="">
        <v-chip size="small" variant="tonal" :color="String(item.value)">{{ item.title }}</v-chip>
      </v-list-item>
    </template>
  </v-select>

  <v-autocomplete
    v-else-if="field.fieldType === 'select' && !useSelectForChoice"
    v-model="localValue"
    :items="staticSelectItems"
    item-title="title"
    item-value="value"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    :required="field.mandatory"
    :readonly="readonly"
    :disabled="disabled"
    :multiple="field.isArray"
    :rules="rules"
    :error-messages="errorMessages"
    variant="outlined"
    clearable
    chips
    :closable-chips="field.isArray"
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
  </v-autocomplete>

  <!-- Relation modal (dataset table picker) -->
  <client-only v-else-if="field.fieldType === 'relation' && useRelationModal">
    <OcLookupDatasetPickerField
      v-model="localValue"
      :multiple="field.isArray"
      :disabled="disabled || readonly"
      :external-picker="datasetPicker"
      :label="fieldLabel"
      :lookup-config="relationLookupConfig"
      :error="!!errorMessages?.length"
      :error-messages="errorMessages"
    />
    <template #fallback>
      <v-skeleton-loader type="text" />
    </template>
  </client-only>

  <!-- Relation Field -->
  <v-select
    v-else-if="field.fieldType === 'relation' && useSelectForChoice"
    v-model="localValue"
    :items="relationOptions"
    item-title="title"
    item-value="value"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    :required="field.mandatory"
    :readonly="readonly"
    :disabled="disabled || relationLoading"
    :loading="relationLoading"
    :multiple="field.isArray"
    :rules="rules"
    :error-messages="errorMessages"
    variant="outlined"
    clearable
    chips
    :closable-chips="field.isArray"
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
    <template #item="{ props: itemProps, item: itemData }">
      <v-list-item v-bind="relationMenuItemProps(itemProps)" :subtitle="itemData.raw?.subtitle || undefined">
        <template v-if="itemData.raw?.showCode && itemData.raw?.code" #append>
          <v-chip size="x-small" variant="tonal" label class="ml-3">{{ itemData.raw.code }}</v-chip>
        </template>
      </v-list-item>
    </template>
  </v-select>

  <v-autocomplete
    v-else-if="field.fieldType === 'relation' && !useSelectForChoice"
    v-model="localValue"
    :items="relationOptions"
    item-title="title"
    item-value="value"
    :label="fieldLabel"
    :hint="fieldHint"
    :persistent-hint="!!fieldHint"
    :required="field.mandatory"
    :readonly="readonly"
    :disabled="disabled || relationLoading"
    :loading="relationLoading"
    :multiple="field.isArray"
    :rules="rules"
    :error-messages="errorMessages"
    variant="outlined"
    clearable
    chips
    :closable-chips="field.isArray"
    density="comfortable"
    :custom-filter="allowAllRelationItems"
    auto-select-first
    @update:search="onRelationSearch"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
    <template #selection="{ item }">
      <span class="text-truncate">
        {{ item.raw?.title || item.title }}
        <span v-if="item.raw?.subtitle" class="text-medium-emphasis"> · {{ item.raw.subtitle }}</span>
      </span>
    </template>
    <template #item="{ props: itemProps, item: itemData }">
      <v-list-item v-bind="relationMenuItemProps(itemProps)" :subtitle="itemData.raw?.subtitle || undefined">
        <template v-if="itemData.raw?.showCode && itemData.raw?.code" #append>
          <v-chip size="x-small" variant="tonal" label class="ml-3">{{ itemData.raw.code }}</v-chip>
        </template>
      </v-list-item>
    </template>
  </v-autocomplete>
  
  <!-- Persons and person groups use the directory picker above. -->
  
  <!-- Incremental Field (Read-only) -->
  <v-text-field
    v-else-if="field.fieldType === 'incremental'"
    :model-value="localValue || '(Otomatik)'"
    :label="fieldLabel"
    :hint="fieldHint || 'Bu alan otomatik olarak oluşturulacaktır'"
    persistent-hint
    readonly
    disabled
    variant="outlined"
    density="comfortable"
  >
    <template v-slot:prepend-inner>
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis mr-2"></v-icon>
    </template>
  </v-text-field>
  
  <!-- File Field -->
  <div v-else-if="field.fieldType === 'file'">
    <div class="d-flex align-center ga-2 mb-2">
      <v-icon :icon="fieldTypeIcon" size="20" class="text-medium-emphasis"></v-icon>
      <v-label class="text-body-1 font-weight-medium">{{ fieldLabel }}</v-label>
    </div>
    <FileUploadField
      :field="field"
      v-model="localValue"
      :readonly="readonly"
      :disabled="disabled"
      :error-messages="errorMessages"
      :dataset-name="datasetName"
    />
  </div>
  
  <!-- Unknown Field Type -->
  <v-alert
    v-else
    type="warning"
    variant="tonal"
    density="compact"
  >
    Bilinmeyen field type: {{ field.fieldType }}
  </v-alert>
</template>
