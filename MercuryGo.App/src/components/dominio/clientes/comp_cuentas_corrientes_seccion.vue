<template>
  <div class="mercury-finanzas-seccion">
    <!-- Tarjeta Resumen General -->
    <ion-card class="mercury-card-metricas">
      <ion-card-content>
        <div class="mercury-metricas-grid">
          <div class="mercury-metrica-caja">
            <span class="mercury-metrica-label">Deuda Total en Calle:</span>
            <strong class="mercury-metrica-valor text-warning">
              {{ formatearMoneda(metricasFinanzas.deuda_total) }}
            </strong>
          </div>
          <div class="mercury-metrica-caja">
            <span class="mercury-metrica-label">Clientes con Saldo Deudor:</span>
            <strong class="mercury-metrica-valor">{{ metricasFinanzas.clientes_con_deuda }}</strong>
          </div>
        </div>
        <div v-if="metricasFinanzas.total_comprobantes_pendientes > 0" class="mercury-alerta-pendientes">
          <ion-icon :icon="timeOutline" color="warning" />
          <span>Hay <strong>{{ metricasFinanzas.total_comprobantes_pendientes }}</strong> comprobante(s) esperando tu aprobación.</span>
        </div>
      </ion-card-content>
    </ion-card>

    <!-- Spinner cargando finanzas -->
    <div v-if="cargandoFinanzas" class="mercury-finanzas-loading">
      <ion-spinner name="crescent" color="primary" />
      <p>Actualizando cuentas corrientes…</p>
    </div>

    <!-- Lista de Clientes con Estado Financiero -->
    <ion-list v-else class="mercury-finanzas-lista">
      <ion-card v-for="item in cuentasClientes" :key="item.cliente_id" class="mercury-card-cliente-cc">
        <ion-card-header>
          <div class="mercury-cc-cabecera">
            <div>
              <ion-card-title class="mercury-cc-titulo">{{ item.razon_social }}</ion-card-title>
              <ion-card-subtitle>CUIT: {{ item.cuit }} · {{ item.localidad || 'General' }}</ion-card-subtitle>
            </div>
            <ion-badge :color="item.saldo_deudor > 0 ? 'warning' : 'success'" class="mercury-badge-deuda">
              {{ item.saldo_deudor > 0 ? 'Debe: ' + formatearMoneda(item.saldo_deudor) : 'Al Día' }}
            </ion-badge>
          </div>
        </ion-card-header>
        <ion-card-content>
          <div class="mercury-cc-totales-fila">
            <span>Facturado: <strong>{{ formatearMoneda(item.total_facturado) }}</strong></span>
            <span>Acreditado: <strong class="text-success">{{ formatearMoneda(item.total_pagado) }}</strong></span>
          </div>

          <!-- Comprobantes pendientes de auditar de este cliente -->
          <div v-if="item.comprobantes_pendientes_conteo > 0" class="mercury-cc-comprobantes-box">
            <div class="mercury-box-titulo">
              <ion-icon :icon="cardOutline" color="warning" />
              <span>Comprobantes esperando aprobación ({{ item.comprobantes_pendientes_conteo }}):</span>
            </div>

            <div
              v-for="comp in item.comprobantes_pendientes"
              :key="comp.tipo === 'cuenta_corriente' ? `cc-${comp.pago_cuenta_id}` : `ped-${comp.pedido_id}`"
              class="mercury-item-comprobante-fila"
            >
              <div class="mercury-comp-info">
                <strong>{{ comp.tipo === 'cuenta_corriente' ? `Pago Cta. Cte. #${comp.pago_cuenta_id}` : `Orden ${comp.pedido_numero}` }}</strong>
                <span>Monto: {{ formatearMoneda(comp.tipo === 'cuenta_corriente' ? comp.monto : comp.total) }}</span>
              </div>
              <div class="mercury-comp-botones">
                <ion-button
                  v-if="comp.comprobante_url"
                  size="small"
                  fill="outline"
                  color="tertiary"
                  @click="verArchivoComprobante(comp)"
                >
                  Ver Foto / PDF
                </ion-button>
                <ion-button
                  size="small"
                  color="success"
                  @click="aprobarComprobanteDirecto(comp)"
                >
                  ✔ Aprobar
                </ion-button>
                <ion-button
                  size="small"
                  color="danger"
                  fill="outline"
                  @click="rechazarComprobanteDirecto(comp)"
                >
                  ✖ Rechazar
                </ion-button>
              </div>
            </div>
          </div>
        </ion-card-content>
      </ion-card>
    </ion-list>

    <!-- Toast local para feedback de auditoría bancaria -->
    <ion-toast
      :is-open="toast.visible.value"
      :message="toast.mensaje.value"
      :color="toast.color.value"
      duration="3000"
      @didDismiss="toast.ocultar"
    />
  </div>
</template>

<script setup>
import { formatearMoneda } from '@/utils/formato';
import { ref, onMounted } from 'vue';
import {
  IonCard,
  IonCardHeader,
  IonCardTitle,
  IonCardSubtitle,
  IonCardContent,
  IonList,
  IonBadge,
  IonButton,
  IonIcon,
  IonSpinner,
  IonToast,
  alertController
} from '@ionic/vue';
import {
  timeOutline,
  cardOutline
} from 'ionicons/icons';

import { pedidos_service } from '@/services/pedidos_service';
import { compartir_archivo } from '@/services/compartir_service';
import { vibrar_toque, vibrar_exito, vibrar_error } from '@/services/vibracion_service';
import { useToast } from '@/composables/useToast';

const emit = defineEmits(['metricas_actualizadas']);

const toast = useToast();
const cargandoFinanzas = ref(false);
const cuentasClientes = ref([]);
const metricasFinanzas = ref({
  deuda_total: 0,
  clientes_con_deuda: 0,
  total_comprobantes_pendientes: 0
});

const cargarFinanzas = async () => {
  cargandoFinanzas.value = true;
  try {
    const res = await pedidos_service.obtener_cuentas_corrientes_clientes();
    cuentasClientes.value = res.clientes || [];
    metricasFinanzas.value = res.metricas || {
      deuda_total: 0,
      clientes_con_deuda: 0,
      total_comprobantes_pendientes: 0
    };
    emit('metricas_actualizadas', metricasFinanzas.value);
  } catch (err) {
    console.error('Error al cargar cuentas corrientes:', err);
  } finally {
    cargandoFinanzas.value = false;
  }
};

const obtenerExtensionArchivo = (urlRelativa, tipoBlob) => {
  const match = String(urlRelativa || '').match(/\.([a-z0-9]+)(?:\?|$)/i);
  if (match) return match[1].toLowerCase();
  if (tipoBlob?.includes('pdf')) return 'pdf';
  if (tipoBlob?.includes('png')) return 'png';
  if (tipoBlob?.includes('webp')) return 'webp';
  return 'jpg';
};

const verArchivoComprobante = async (comp) => {
  vibrar_toque();
  const esPagoCC = comp?.tipo === 'cuenta_corriente';
  const id = esPagoCC ? comp?.pago_cuenta_id : comp?.pedido_id;
  if (!id) {
    toast.mostrarError('No se pudo identificar el comprobante seleccionado.');
    return;
  }

  try {
    toast.mostrarInfo('Descargando comprobante protegido…');
    const blob = esPagoCC
      ? await pedidos_service.descargar_archivo_pago_cuenta(id)
      : await pedidos_service.descargar_archivo_comprobante(id);

    const ext = obtenerExtensionArchivo(comp?.comprobante_url, blob?.type);
    const nombreBase = esPagoCC ? `comprobante-cc-${id}` : `comprobante-${comp?.pedido_numero || id}`;
    const resultado = await compartir_archivo({
      nombre_archivo: `${nombreBase}.${ext}`,
      blob,
      titulo: esPagoCC ? `Comprobante Pago #${id}` : `Comprobante ${comp?.pedido_numero || id}`,
      texto: 'Comprobante de pago adjunto de MercuryGO.'
    });

    if (!resultado.ok && resultado.mensaje) {
      toast.mostrarAdvertencia(resultado.mensaje);
    }
  } catch (err) {
    await vibrar_error();
    toast.mostrarError(err.mensaje || err.message || 'No se pudo descargar el comprobante.');
  }
};

const aprobarComprobanteDirecto = async (comp) => {
  const esPagoCC = comp?.tipo === 'cuenta_corriente';
  const id = esPagoCC ? comp?.pago_cuenta_id : (comp?.pedido_id || comp);
  const montoSugerido = esPagoCC ? (comp?.monto || 0) : (comp?.total || 0);

  const alert = await alertController.create({
    header: 'Auditoría Bancaria',
    subHeader: esPagoCC ? `Pago Cta. Cte. #${id}` : `Orden ${comp?.pedido_numero || id}`,
    message: 'Ingresá el monto exacto acreditado en la cuenta de la empresa:',
    inputs: [
      {
        name: 'monto',
        type: 'number',
        placeholder: 'Monto acreditado',
        value: montoSugerido.toString(),
        min: 1
      }
    ],
    buttons: [
      {
        text: 'Cancelar',
        role: 'cancel'
      },
      {
        text: 'Aprobar Pago',
        handler: async (data) => {
          const rawMonto = data?.monto;
          if (!rawMonto) {
            toast.mostrarError('Por favor ingresá un monto válido mayor a 0.');
            return false;
          }

          const monto = parseFloat(String(rawMonto).replace(/\./g, '').replace(',', '.'));
          if (isNaN(monto) || monto <= 0) {
            toast.mostrarError('Por favor ingresá un monto válido mayor a 0.');
            return false;
          }

          try {
            vibrar_toque();
            if (esPagoCC) {
              await pedidos_service.aprobar_pago_cuenta_corriente(id, monto);
            } else {
              await pedidos_service.aprobar_comprobante(id, monto);
            }
            await vibrar_exito();
            toast.mostrarExito('¡Comprobante aprobado exitosamente!');
            await cargarFinanzas();
            return true;
          } catch (err) {
            await vibrar_error();
            toast.mostrarError(err.mensaje || err.message || 'No se pudo aprobar el comprobante.');
            return false;
          }
        }
      }
    ]
  });

  await alert.present();
};

const rechazarComprobanteDirecto = async (comp) => {
  const esPagoCC = comp?.tipo === 'cuenta_corriente';
  const id = esPagoCC ? comp?.pago_cuenta_id : (comp?.pedido_id || comp);

  const alert = await alertController.create({
    header: 'Rechazar Comprobante',
    subHeader: esPagoCC ? `Pago Cta. Cte. #${id}` : `Orden ${comp?.pedido_numero || id}`,
    message: 'Ingresá el motivo del rechazo del comprobante de pago:',
    inputs: [
      {
        name: 'motivo',
        type: 'text',
        placeholder: 'Motivo de rechazo',
        value: 'Comprobante no acreditado en cuenta'
      }
    ],
    buttons: [
      {
        text: 'Cancelar',
        role: 'cancel'
      },
      {
        text: 'Rechazar Pago',
        role: 'destructive',
        handler: async (data) => {
          const motivo = data?.motivo?.trim();
          if (!motivo) {
            toast.mostrarError('Por favor especificá el motivo del rechazo.');
            return false;
          }

          try {
            vibrar_toque();
            if (esPagoCC) {
              await pedidos_service.rechazar_pago_cuenta_corriente(id, motivo);
            } else {
              await pedidos_service.rechazar_comprobante(id, motivo);
            }
            await vibrar_exito();
            toast.mostrarExito('Comprobante rechazado correctamente.');
            await cargarFinanzas();
            return true;
          } catch (err) {
            await vibrar_error();
            toast.mostrarError(err.mensaje || err.message || 'No se pudo rechazar el comprobante.');
            return false;
          }
        }
      }
    ]
  });

  await alert.present();
};

onMounted(() => {
  cargarFinanzas();
});

defineExpose({
  cargarFinanzas,
  metricasFinanzas
});
</script>

<style scoped>
.mercury-finanzas-seccion {
  padding: 0 12px calc(24px + env(safe-area-inset-bottom, 0px)) 12px;
}

.mercury-card-metricas {
  margin: 0 0 16px 0;
  border-radius: var(--mercury-radius-md, 12px);
  background: var(--mercury-bg-card);
  border: 1px solid var(--mercury-border-subtle);
}

.mercury-metricas-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(140px, 1fr));
  gap: 12px;
}

.mercury-metrica-caja {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.mercury-metrica-label {
  font-size: 0.8rem;
  color: var(--mercury-text-muted);
}

.mercury-metrica-valor {
  font-size: 1.25rem;
  font-weight: 800;
  color: var(--mercury-text-title);
  font-variant-numeric: tabular-nums;
}

.mercury-alerta-pendientes {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: 12px;
  padding-top: 10px;
  border-top: 1px dashed var(--mercury-border-subtle);
  font-size: 0.88rem;
  color: var(--mercury-text-body);
}

.mercury-finanzas-loading {
  text-align: center;
  padding: 30px;
  color: var(--mercury-text-muted);
}

.mercury-card-cliente-cc {
  margin: 0 0 14px 0;
  border-radius: var(--mercury-radius-md, 12px);
  box-shadow: var(--mercury-card-shadow);
}

.mercury-cc-cabecera {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  flex-wrap: wrap;
  gap: 8px;
}

.mercury-cc-titulo {
  font-size: 1.05rem;
  font-weight: 700;
  color: var(--mercury-text-title);
}

.mercury-badge-deuda {
  font-size: 0.82rem;
  padding: 6px 10px;
  border-radius: var(--mercury-radius-sm, 6px);
  font-variant-numeric: tabular-nums;
}

.mercury-cc-totales-fila {
  display: flex;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
  font-size: 0.9rem;
  margin-bottom: 10px;
  font-variant-numeric: tabular-nums;
}

.mercury-cc-comprobantes-box {
  margin-top: 10px;
  padding: 10px;
  border-radius: var(--mercury-radius-sm, 8px);
  background: var(--mercury-bg-item);
  border-left: 3px solid var(--ion-color-warning);
}

.mercury-box-titulo {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 0.85rem;
  font-weight: 700;
  margin-bottom: 8px;
  color: var(--mercury-text-title);
}

.mercury-item-comprobante-fila {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  padding: 8px 0;
  border-top: 1px dashed var(--mercury-border-subtle);
}

.mercury-comp-info {
  display: flex;
  flex-direction: column;
  font-size: 0.85rem;
  font-variant-numeric: tabular-nums;
}

.mercury-comp-botones {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.mercury-comp-botones ion-button {
  min-height: var(--mercury-touch-min, 44px);
}
</style>
