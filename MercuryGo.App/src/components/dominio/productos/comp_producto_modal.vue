<template>
  <ion-modal :is-open="abierto" @didDismiss="$emit('cerrar')">
    <ion-header>
      <ion-toolbar color="primary">
        <ion-title>{{ producto ? 'Editar Mercadería' : 'Nuevo Producto' }}</ion-title>
        <ion-buttons slot="end">
          <ion-button @click="$emit('cerrar')">Cerrar</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>

    <ion-content class="ion-padding">
      <div class="mercury-modal-stack">
        <!-- Bloque de Foto del Producto -->
        <div class="mercury-foto-bloque">
          <div class="mercury-foto-preview">
            <img
              v-if="srcFotoPreview"
              :src="srcFotoPreview"
              alt="Foto Producto"
              class="mercury-foto-img"
              @error="alFallarImagen"
            />
            <div v-else class="mercury-foto-sin-img">
              <ion-icon :icon="cubeOutline" />
            </div>
            <div v-if="subiendoFoto" class="mercury-foto-loading">
              <ion-spinner name="crescent" color="primary" />
            </div>
          </div>

          <ion-button
            size="small"
            fill="outline"
            color="primary"
            class="mercury-btn-foto-accion"
            :disabled="subiendoFoto"
            @click="fotoProducto.abrirSelector()"
          >
            <ion-icon slot="start" :icon="cameraOutline" />
            {{ srcFotoPreview ? 'Cambiar Foto' : 'Cargar Foto' }}
          </ion-button>
        </div>

        <div class="mercury-modal-subtitulo">
          <p>Defina las propiedades del producto para la lista oficial y el catálogo comercial de MercuryGO.</p>
        </div>

        <ion-list class="mercury-form-list">
          <ion-item class="mercury-form-item">
            <ion-input
              v-model="formulario.nombre"
              label="Nombre del Producto / Marca *"
              label-placement="stacked"
              placeholder="Ej: Aceite de Girasol 1.5L"
              required
            />
          </ion-item>

          <ion-item class="mercury-form-item">
            <ion-select
              v-model="formulario.categoria_id"
              label="Categoría *"
              label-placement="stacked"
              placeholder="Seleccionar categoría"
              interface="action-sheet"
              cancel-text="Cancelar"
            >
              <ion-select-option
                v-for="cat in categorias"
                :key="cat.id"
                :value="cat.id"
              >
                {{ cat.nombre }}
              </ion-select-option>
            </ion-select>
          </ion-item>

          <ion-item class="mercury-form-item">
            <ion-input
              v-model.number="formulario.precio"
              type="number"
              label="Precio Unitario ($) *"
              label-placement="stacked"
              placeholder="0.00"
              required
            />
          </ion-item>

          <ion-item class="mercury-form-item">
            <ion-textarea
              v-model="formulario.descripcion"
              label="Descripción / Presentación"
              label-placement="stacked"
              placeholder="Ej: Caja x 12 unidades, bulto cerrado"
              :rows="2"
            />
          </ion-item>

          <!-- Toggle: Disponible en stock -->
          <ion-item class="mercury-form-item" lines="inset">
            <ion-label>
              <h3>En Stock / Disponible</h3>
              <p>Permite a los clientes agregarlo a pedidos</p>
            </ion-label>
            <ion-toggle
              slot="end"
              :checked="formulario.disponible"
              @ionChange="formulario.disponible = $event.detail.checked"
            />
          </ion-item>

          <!-- Toggle: En Oferta Destacada -->
          <ion-item class="mercury-form-item" lines="inset">
            <ion-label>
              <h3>🔥 En Oferta Especial</h3>
              <p>Se destaca en Inicio y en el filtro de ofertas</p>
            </ion-label>
            <ion-toggle
              slot="end"
              color="danger"
              :checked="formulario.en_oferta"
              @ionChange="formulario.en_oferta = $event.detail.checked"
            />
          </ion-item>

          <!-- Control de Stock (D2) -->
          <ion-item class="mercury-form-item">
            <ion-input
              v-model.number="formulario.stock_actual"
              type="number"
              label="Stock Actual (Unidades en Depósito)"
              label-placement="stacked"
              placeholder="100"
            />
          </ion-item>
          <ion-item class="mercury-form-item" lines="none">
            <ion-input
              v-model.number="formulario.stock_minimo"
              type="number"
              label="Stock Mínimo de Alerta"
              label-placement="stacked"
              placeholder="10"
            />
          </ion-item>
        </ion-list>

        <!-- Mensaje de error si la validación falla -->
        <div v-if="errorMensaje" class="mercury-error-aviso">
          <ion-icon :icon="alertCircleOutline" />
          <span>{{ errorMensaje }}</span>
        </div>

        <div class="mercury-modal-footer">
          <ion-button
            expand="block"
            color="success"
            :disabled="!esValido || guardando || subiendoFoto"
            @click="guardar"
          >
            <ion-spinner v-if="guardando" name="dots" />
            <span v-else>{{ producto ? 'Actualizar Producto' : 'Crear Producto' }}</span>
          </ion-button>
        </div>
      </div>

      <!-- Action Sheet para tomar foto o elegir de galería -->
      <ion-action-sheet
        :is-open="fotoProducto.mostrarActionSheet.value"
        header="Foto del Producto"
        :buttons="fotoProducto.botones.value"
        @didDismiss="fotoProducto.mostrarActionSheet.value = false"
      />

      <!-- Input file invisible para navegador web o selección de archivo -->
      <input
        :ref="(el) => fotoProducto.inputArchivoWeb.value = el"
        type="file"
        accept="image/*"
        style="display: none;"
        @change="fotoProducto.alSeleccionarArchivoWeb"
      />
    </ion-content>
  </ion-modal>
</template>

<script setup>
import { ref, computed, watch, onBeforeUnmount } from 'vue';
import {
  IonModal,
  IonHeader,
  IonToolbar,
  IonTitle,
  IonButtons,
  IonButton,
  IonContent,
  IonList,
  IonItem,
  IonInput,
  IonTextarea,
  IonSelect,
  IonSelectOption,
  IonToggle,
  IonLabel,
  IonIcon,
  IonSpinner,
  IonActionSheet
} from '@ionic/vue';
import { alertCircleOutline, cameraOutline, cubeOutline } from 'ionicons/icons';
import { productos_store } from '@/stores/productos_store';
import { productos_service } from '@/services/productos_service';
import { resolver_url_imagen } from '@/utils/imagenes';
import { vibrar_toque, vibrar_exito, vibrar_error } from '@/services/vibracion_service';
import { useFotoProducto } from '@/composables/useFotoProducto';

const props = defineProps({
  abierto: { type: Boolean, default: false },
  producto: { type: Object, default: null }
});

const emit = defineEmits(['cerrar', 'producto_guardado']);

const guardando = ref(false);
const subiendoFoto = ref(false);
const errorMensaje = ref('');
const imagenUrlActual = ref(null);
const previewLocalUrl = ref(null);
const fallbackAssetUrl = ref(null);
const archivoFotoPendiente = ref(null);

const limpiarPreviewLocal = () => {
  if (previewLocalUrl.value) {
    try { URL.revokeObjectURL(previewLocalUrl.value); } catch {}
    previewLocalUrl.value = null;
  }
};

const srcFotoPreview = computed(() => {
  if (previewLocalUrl.value) return previewLocalUrl.value;
  if (fallbackAssetUrl.value) return fallbackAssetUrl.value;
  if (imagenUrlActual.value) return resolver_url_imagen(imagenUrlActual.value);
  return null;
});

const alFallarImagen = () => {
  if (previewLocalUrl.value) {
    limpiarPreviewLocal();
    return;
  }
  if (imagenUrlActual.value && imagenUrlActual.value.startsWith('/seed/productos/') && !fallbackAssetUrl.value) {
    const nombre = imagenUrlActual.value.split('/').pop();
    fallbackAssetUrl.value = `/assets/productos/${nombre}`;
    return;
  }
  fallbackAssetUrl.value = null;
  imagenUrlActual.value = null;
};

onBeforeUnmount(limpiarPreviewLocal);

const fotoProducto = useFotoProducto({
  onFotoCapturada: async (archivo) => {
    await procesarArchivoFoto(archivo);
  },
  onError: (msg) => {
    errorMensaje.value = msg;
  }
});

const formulario = ref({
  nombre: '',
  categoria_id: null,
  descripcion: '',
  precio: 0,
  disponible: true,
  en_oferta: false,
  stock_actual: 100,
  stock_minimo: 10
});

const categorias = computed(() => productos_store.categorias);

const esValido = computed(() => {
  return (
    formulario.value.nombre?.trim().length > 0 &&
    formulario.value.categoria_id &&
    formulario.value.precio > 0
  );
});

watch(
  () => props.producto,
  (prod) => {
    if (prod) {
      formulario.value = {
        nombre: prod.nombre || '',
        categoria_id: prod.categoria_id || (categorias.value[0]?.id ?? null),
        descripcion: prod.descripcion || '',
        precio: prod.precio || 0,
        disponible: prod.disponible ?? true,
        en_oferta: prod.en_oferta ?? false,
        stock_actual: prod.stock_actual ?? 100,
        stock_minimo: prod.stock_minimo ?? 10
      };
      imagenUrlActual.value = prod.imagen_url || null;
    } else {
      formulario.value = {
        nombre: '',
        categoria_id: categorias.value[0]?.id ?? 1,
        descripcion: '',
        precio: 0,
        disponible: true,
        en_oferta: false,
        stock_actual: 100,
        stock_minimo: 10
      };
      imagenUrlActual.value = null;
    }
    limpiarPreviewLocal();
    fallbackAssetUrl.value = null;
    archivoFotoPendiente.value = null;
    errorMensaje.value = '';
  },
  { immediate: true }
);


const procesarArchivoFoto = async (archivo) => {
  limpiarPreviewLocal();
  fallbackAssetUrl.value = null;
  previewLocalUrl.value = URL.createObjectURL(archivo);
  errorMensaje.value = '';

  if (props.producto?.id) {
    // Mostrar preview local al instante y subir al servidor en paralelo
    subiendoFoto.value = true;
    try {
      const res = await productos_service.subir_imagen(props.producto.id, archivo);
      imagenUrlActual.value = res.imagen_url;
      props.producto.imagen_url = res.imagen_url;
      await Promise.all([
        productos_store.cargar_listado(true),
        productos_store.cargar_resumen()
      ]);
      await vibrar_exito();
    } catch (err) {
      limpiarPreviewLocal();
      await vibrar_error();
      errorMensaje.value = err.message || 'Error al subir la foto del producto.';
    } finally {
      subiendoFoto.value = false;
    }
  } else {
    // Si es un producto nuevo que aún no se creó, guardar el archivo temporalmente
    archivoFotoPendiente.value = archivo;
    vibrar_toque();
  }
};

const guardar = async () => {
  if (!esValido.value) return;
  guardando.value = true;
  errorMensaje.value = '';

  try {
    const payload = {
      nombre: formulario.value.nombre.trim(),
      categoria_id: formulario.value.categoria_id,
      descripcion: formulario.value.descripcion?.trim() || null,
      precio: Number(formulario.value.precio),
      disponible: Boolean(formulario.value.disponible),
      en_oferta: Boolean(formulario.value.en_oferta),
      stock_actual: Number(formulario.value.stock_actual ?? 100),
      stock_minimo: Number(formulario.value.stock_minimo ?? 10),
      imagen_url: imagenUrlActual.value || props.producto?.imagen_url || null
    };

    if (props.producto?.id) {
      await productos_store.guardar_producto(payload, props.producto.id);
    } else {
      const res = await productos_service.crear(payload);
      const nuevoId = res.producto?.id;
      if (nuevoId && archivoFotoPendiente.value) {
        await productos_service.subir_imagen(nuevoId, archivoFotoPendiente.value);
      }
      await productos_store.cargar_resumen();
      await productos_store.cargar_listado(true);
    }

    await vibrar_exito();
    emit('producto_guardado');
    emit('cerrar');
  } catch (err) {
    await vibrar_error();
    errorMensaje.value = err.message || 'Error al guardar el producto.';
  } finally {
    guardando.value = false;
  }
};
</script>

<style scoped>
.mercury-modal-stack {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.mercury-foto-bloque {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 10px;
  padding: 10px 0;
}

.mercury-foto-preview {
  position: relative;
  width: 140px;
  height: 140px;
  border-radius: 14px;
  background: var(--ion-color-light, #f1f5f9);
  display: flex;
  align-items: center;
  justify-content: center;
  overflow: hidden;
  box-shadow: 0 4px 10px rgba(0, 0, 0, 0.08);
}

.mercury-foto-img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.mercury-foto-sin-img {
  font-size: 3.5rem;
  color: var(--ion-color-medium, #94a3b8);
}

.mercury-foto-loading {
  position: absolute;
  inset: 0;
  background: rgba(255, 255, 255, 0.7);
  display: flex;
  align-items: center;
  justify-content: center;
}

.mercury-btn-foto-accion {
  --border-radius: 8px;
  font-weight: 600;
}

.mercury-modal-subtitulo p {
  margin: 0;
  font-size: 0.88rem;
  color: var(--ion-color-medium, #64748b);
  line-height: 1.4;
}

.mercury-form-list {
  background: transparent;
  padding: 0;
}

.mercury-form-item {
  --background: var(--ion-color-light, #f8fafc);
  margin-bottom: 10px;
  border-radius: 8px;
}

.mercury-error-aviso {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: rgba(239, 68, 68, 0.1);
  color: var(--ion-color-danger, #ef4444);
  border-radius: 8px;
  font-size: 0.88rem;
}

.mercury-modal-footer {
  margin-top: 10px;
}
</style>
