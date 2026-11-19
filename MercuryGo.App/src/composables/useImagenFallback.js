import { ref } from 'vue';
import { resolver_url_imagen } from '@/utils/imagenes';

/**
 * Composable para resolución reactiva de URLs de imágenes y manejo de fallbacks.
 * Cuando una imagen de seed (/seed/productos/*) falla, redirige automáticamente
 * a los assets locales de la aplicación (/assets/productos/*).
 * Asocia cada fallback/error a la URL exacta que falló para que un cambio de foto
 * se refleje al instante sin requerir recargar la vista.
 */
export function useImagenFallback() {
  const fallbacks = ref({});
  const errores = ref({});

  function obtenerSrc(id, imagen_url) {
    const entrada = fallbacks.value[id];
    if (entrada && entrada.url === imagen_url) {
      return entrada.fallback;
    }
    return resolver_url_imagen(imagen_url);
  }

  function marcarError(id, imagen_url) {
    const entrada = fallbacks.value[id];
    if (imagen_url && imagen_url.startsWith('/seed/productos/') && (!entrada || entrada.url !== imagen_url)) {
      const nombre = imagen_url.split('/').pop();
      fallbacks.value[id] = { url: imagen_url, fallback: `/assets/productos/${nombre}` };
      return;
    }
    errores.value[id] = imagen_url || true;
  }

  function limpiarError(id) {
    delete fallbacks.value[id];
    delete errores.value[id];
  }

  function tieneError(id, imagen_url) {
    const err = errores.value[id];
    if (!err) return false;
    if (imagen_url !== undefined && err !== true) {
      return err === imagen_url;
    }
    return true;
  }

  return {
    fallbacks,
    errores,
    obtenerSrc,
    marcarError,
    limpiarError,
    tieneError
  };
}
