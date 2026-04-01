import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';

// loadEnv: đọc .env theo mode, không dùng process.env (tránh lỗi TS khi thiếu @types/node)
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, '.', '');
  const apiTarget = env.VITE_API_BASE_URL || 'http://localhost:3000';

  return {
    plugins: [react()],
    server: {
      port: 6868, // Frontend chạy trên port 6868
      open: true, // Tự mở trình duyệt vào http://localhost:6868 khi chạy dev
      host: '0.0.0.0', // Cho phép truy cập từ bên ngoài (cần cho ngrok)
      allowedHosts: [
        'localhost',
        '.ngrok-free.dev', // Cho phép tất cả subdomain của ngrok
        '.ngrok.io', // Cho phép cả domain ngrok cũ
        '.ngrok.app' // Cho phép cả domain ngrok mới
      ],
      proxy: {
        '/api': {
          target: apiTarget, // Web API (dotnet run / launchSettings "http")
          changeOrigin: true,
          secure: false
        }
      }
    }
  };
});
